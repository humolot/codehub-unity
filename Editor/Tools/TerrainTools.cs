using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using Newtonsoft.Json.Linq;
using McpUnity.Utils;

namespace McpUnity.Tools
{
    /// <summary>
    /// Shared helpers for the terrain tool set — resolving a Terrain by
    /// idOrName (same convention as GetGameObjectTool) and converting
    /// between normalized heightmap values (0..1) and world-space heights.
    /// </summary>
    internal static class TerrainToolUtils
    {
        public static Terrain FindTerrain(string idOrName, out JObject error)
        {
            error = null;
            GameObject go = null;

            if (int.TryParse(idOrName, out int instanceId))
            {
                go = UnityObjectId.ObjectFromId(instanceId) as GameObject;
            }
            else
            {
                go = GameObject.Find(idOrName);
            }

            if (go == null)
            {
                error = McpUnitySocketHandler.CreateErrorResponse(
                    $"GameObject with '{idOrName}' reference not found",
                    "not_found_error"
                );
                return null;
            }

            Terrain terrain = go.GetComponent<Terrain>();
            if (terrain == null)
            {
                error = McpUnitySocketHandler.CreateErrorResponse(
                    $"GameObject '{idOrName}' does not have a Terrain component",
                    "validation_error"
                );
                return null;
            }

            return terrain;
        }

        /// <summary>
        /// Resolves an optional normalized region {xMin,xMax,zMin,zMax} (each
        /// 0..1 across the terrain) into heightmap grid coordinates. Missing
        /// bounds default to the full terrain.
        /// </summary>
        public static void ResolveRegion(JObject region, int resolution, out int xBase, out int zBase, out int width, out int height)
        {
            float xMin = region?["xMin"]?.ToObject<float?>() ?? 0f;
            float xMax = region?["xMax"]?.ToObject<float?>() ?? 1f;
            float zMin = region?["zMin"]?.ToObject<float?>() ?? 0f;
            float zMax = region?["zMax"]?.ToObject<float?>() ?? 1f;

            xMin = Mathf.Clamp01(xMin);
            xMax = Mathf.Clamp01(xMax);
            zMin = Mathf.Clamp01(zMin);
            zMax = Mathf.Clamp01(zMax);

            int gridMax = resolution - 1;
            xBase = Mathf.RoundToInt(xMin * gridMax);
            zBase = Mathf.RoundToInt(zMin * gridMax);
            int xEnd = Mathf.RoundToInt(xMax * gridMax);
            int zEnd = Mathf.RoundToInt(zMax * gridMax);

            width = Mathf.Max(1, xEnd - xBase + 1);
            height = Mathf.Max(1, zEnd - zBase + 1);

            // Clamp so the region never runs past the heightmap edge.
            width = Mathf.Min(width, resolution - xBase);
            height = Mathf.Min(height, resolution - zBase);
        }
    }

    /// <summary>
    /// Tool for creating a new Terrain GameObject with a saved TerrainData asset.
    /// </summary>
    public class CreateTerrainTool : McpToolBase
    {
        public CreateTerrainTool()
        {
            Name = "create_terrain";
            Description = "Creates a new flat Terrain GameObject with a saved TerrainData asset";
        }

        public override JObject Execute(JObject parameters)
        {
            string name = parameters["name"]?.ToObject<string>() ?? "Terrain";
            float width = parameters["width"]?.ToObject<float?>() ?? 500f;
            float length = parameters["length"]?.ToObject<float?>() ?? 500f;
            float height = parameters["height"]?.ToObject<float?>() ?? 200f;
            int heightmapResolution = parameters["heightmapResolution"]?.ToObject<int?>() ?? 513;
            string folderPath = parameters["folderPath"]?.ToObject<string>() ?? "Assets/Terrains";

            float posX = parameters["position"]?["x"]?.ToObject<float?>() ?? 0f;
            float posY = parameters["position"]?["y"]?.ToObject<float?>() ?? 0f;
            float posZ = parameters["position"]?["z"]?.ToObject<float?>() ?? 0f;

            if (!AssetDatabase.IsValidFolder(folderPath))
            {
                string[] parts = folderPath.Split(new[] { '/' }, StringSplitOptions.RemoveEmptyEntries);
                string current = "Assets";
                for (int i = 0; i < parts.Length; i++)
                {
                    if (i == 0 && parts[i] == "Assets") continue;
                    string next = current + "/" + parts[i];
                    if (!AssetDatabase.IsValidFolder(next))
                    {
                        AssetDatabase.CreateFolder(current, parts[i]);
                    }
                    current = next;
                }
            }

            try
            {
                TerrainData terrainData = new TerrainData();
                terrainData.heightmapResolution = heightmapResolution;
                terrainData.size = new Vector3(width, height, length);

                string dataPath = AssetDatabase.GenerateUniqueAssetPath($"{folderPath}/{name}Data.asset");
                AssetDatabase.CreateAsset(terrainData, dataPath);

                GameObject terrainObject = Terrain.CreateTerrainGameObject(terrainData);
                terrainObject.name = name;
                terrainObject.transform.position = new Vector3(posX, posY, posZ);

                EditorUtility.SetDirty(terrainData);
                AssetDatabase.SaveAssets();

                McpLogger.LogInfo($"Created terrain '{name}' ({width}x{length}, max height {height})");

                return new JObject
                {
                    ["success"] = true,
                    ["type"] = "text",
                    ["message"] = $"Successfully created terrain '{name}'",
                    ["instanceId"] = UnityObjectId.GetObjectId(terrainObject),
                    ["terrainDataPath"] = dataPath
                };
            }
            catch (Exception ex)
            {
                return McpUnitySocketHandler.CreateErrorResponse(
                    $"Error creating terrain: {ex.Message}",
                    "terrain_creation_error"
                );
            }
        }
    }

    /// <summary>
    /// Tool for sculpting an existing terrain's heightmap: flatten, hills
    /// (Perlin noise — "morros"), ramp (linear slope — "descidas/subidas"),
    /// or smooth.
    /// </summary>
    public class SculptTerrainTool : McpToolBase
    {
        public SculptTerrainTool()
        {
            Name = "sculpt_terrain";
            Description = "Sculpts a terrain's heightmap: flatten a region to a height, add procedural hills (Perlin noise), create a linear slope/ramp, or smooth existing terrain";
        }

        public override JObject Execute(JObject parameters)
        {
            string idOrName = parameters["idOrName"]?.ToObject<string>();
            string operation = parameters["operation"]?.ToObject<string>();

            if (string.IsNullOrEmpty(idOrName))
            {
                return McpUnitySocketHandler.CreateErrorResponse("Missing required parameter: idOrName", "validation_error");
            }
            if (string.IsNullOrEmpty(operation))
            {
                return McpUnitySocketHandler.CreateErrorResponse("Missing required parameter: operation", "validation_error");
            }

            Terrain terrain = TerrainToolUtils.FindTerrain(idOrName, out JObject error);
            if (terrain == null) return error;

            TerrainData data = terrain.terrainData;
            int resolution = data.heightmapResolution;
            JObject region = parameters["region"] as JObject;

            TerrainToolUtils.ResolveRegion(region, resolution, out int xBase, out int zBase, out int width, out int height);

            try
            {
                float[,] heights = data.GetHeights(xBase, zBase, width, height);

                switch (operation)
                {
                    case "flatten":
                        ApplyFlatten(heights, width, height, parameters, data.size.y);
                        break;
                    case "hills":
                        ApplyHills(heights, width, height, xBase, zBase, parameters, data.size.y);
                        break;
                    case "ramp":
                        ApplyRamp(heights, width, height, parameters, data.size.y);
                        break;
                    case "smooth":
                        heights = ApplySmooth(heights, width, height, parameters);
                        break;
                    default:
                        return McpUnitySocketHandler.CreateErrorResponse(
                            $"Unknown operation '{operation}'. Use 'flatten', 'hills', 'ramp', or 'smooth'.",
                            "validation_error"
                        );
                }

                data.SetHeights(xBase, zBase, heights);
                EditorUtility.SetDirty(data);
                AssetDatabase.SaveAssets();

                McpLogger.LogInfo($"Sculpted terrain '{terrain.name}' — operation '{operation}'");

                return new JObject
                {
                    ["success"] = true,
                    ["type"] = "text",
                    ["message"] = $"Successfully applied '{operation}' to terrain '{terrain.name}'",
                    ["region"] = new JObject { ["xBase"] = xBase, ["zBase"] = zBase, ["width"] = width, ["height"] = height }
                };
            }
            catch (Exception ex)
            {
                return McpUnitySocketHandler.CreateErrorResponse(
                    $"Error sculpting terrain: {ex.Message}",
                    "terrain_sculpt_error"
                );
            }
        }

        // targetHeight is a world-space height (same units as terrainData.size.y).
        private void ApplyFlatten(float[,] heights, int width, int height, JObject parameters, float maxHeight)
        {
            float targetHeight = parameters["targetHeight"]?.ToObject<float?>() ?? 0f;
            float normalized = maxHeight > 0f ? Mathf.Clamp01(targetHeight / maxHeight) : 0f;

            for (int z = 0; z < height; z++)
            for (int x = 0; x < width; x++)
                heights[z, x] = normalized;
        }

        // amplitude is world-space (added on top of the region's current heights);
        // frequency controls hill size (smaller = larger, rolling hills).
        private void ApplyHills(float[,] heights, int width, int height, int xBase, int zBase, JObject parameters, float maxHeight)
        {
            float amplitude = parameters["amplitude"]?.ToObject<float?>() ?? 20f;
            float frequency = parameters["frequency"]?.ToObject<float?>() ?? 0.02f;
            int octaves = Mathf.Clamp(parameters["octaves"]?.ToObject<int?>() ?? 4, 1, 8);
            int seed = parameters["seed"]?.ToObject<int?>() ?? 0;
            float amplitudeNormalized = maxHeight > 0f ? amplitude / maxHeight : 0f;

            float seedOffsetX = seed * 137.7f;
            float seedOffsetZ = seed * 71.3f;

            for (int z = 0; z < height; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    float noise = 0f;
                    float freq = frequency;
                    float amp = 1f;
                    float ampSum = 0f;

                    for (int o = 0; o < octaves; o++)
                    {
                        float nx = (xBase + x) * freq + seedOffsetX;
                        float nz = (zBase + z) * freq + seedOffsetZ;
                        noise += (Mathf.PerlinNoise(nx, nz) * 2f - 1f) * amp;
                        ampSum += amp;
                        freq *= 2f;
                        amp *= 0.5f;
                    }

                    noise /= Mathf.Max(ampSum, 0.0001f);
                    heights[z, x] = Mathf.Clamp01(heights[z, x] + noise * amplitudeNormalized);
                }
            }
        }

        // Linear slope between fromHeight and toHeight (world-space) across
        // the region, along the X or Z axis.
        private void ApplyRamp(float[,] heights, int width, int height, JObject parameters, float maxHeight)
        {
            float fromHeight = parameters["fromHeight"]?.ToObject<float?>() ?? 0f;
            float toHeight = parameters["toHeight"]?.ToObject<float?>() ?? 0f;
            string axis = parameters["axis"]?.ToObject<string>() ?? "x";

            float fromNorm = maxHeight > 0f ? Mathf.Clamp01(fromHeight / maxHeight) : 0f;
            float toNorm = maxHeight > 0f ? Mathf.Clamp01(toHeight / maxHeight) : 0f;

            for (int z = 0; z < height; z++)
            {
                for (int x = 0; x < width; x++)
                {
                    float t = axis == "z"
                        ? (height > 1 ? (float)z / (height - 1) : 0f)
                        : (width > 1 ? (float)x / (width - 1) : 0f);

                    heights[z, x] = Mathf.Lerp(fromNorm, toNorm, t);
                }
            }
        }

        private float[,] ApplySmooth(float[,] heights, int width, int height, JObject parameters)
        {
            int iterations = Mathf.Clamp(parameters["iterations"]?.ToObject<int?>() ?? 1, 1, 10);

            for (int iter = 0; iter < iterations; iter++)
            {
                float[,] smoothed = new float[height, width];

                for (int z = 0; z < height; z++)
                {
                    for (int x = 0; x < width; x++)
                    {
                        float sum = 0f;
                        int count = 0;

                        for (int dz = -1; dz <= 1; dz++)
                        {
                            for (int dx = -1; dx <= 1; dx++)
                            {
                                int nx = x + dx;
                                int nz = z + dz;
                                if (nx < 0 || nx >= width || nz < 0 || nz >= height) continue;
                                sum += heights[nz, nx];
                                count++;
                            }
                        }

                        smoothed[z, x] = count > 0 ? sum / count : heights[z, x];
                    }
                }

                heights = smoothed;
            }

            return heights;
        }
    }

    /// <summary>
    /// Tool for reading a terrain's size, resolution, and height range —
    /// useful for the AI to know the coordinate space before sculpting.
    /// </summary>
    public class GetTerrainInfoTool : McpToolBase
    {
        public GetTerrainInfoTool()
        {
            Name = "get_terrain_info";
            Description = "Retrieves a terrain's size, heightmap resolution, and current min/max height";
        }

        public override JObject Execute(JObject parameters)
        {
            string idOrName = parameters["idOrName"]?.ToObject<string>();

            if (string.IsNullOrEmpty(idOrName))
            {
                return McpUnitySocketHandler.CreateErrorResponse("Missing required parameter: idOrName", "validation_error");
            }

            Terrain terrain = TerrainToolUtils.FindTerrain(idOrName, out JObject error);
            if (terrain == null) return error;

            TerrainData data = terrain.terrainData;
            int resolution = data.heightmapResolution;
            float[,] heights = data.GetHeights(0, 0, resolution, resolution);

            float minNorm = float.MaxValue;
            float maxNorm = float.MinValue;
            for (int z = 0; z < resolution; z++)
            {
                for (int x = 0; x < resolution; x++)
                {
                    float h = heights[z, x];
                    if (h < minNorm) minNorm = h;
                    if (h > maxNorm) maxNorm = h;
                }
            }

            return new JObject
            {
                ["success"] = true,
                ["type"] = "text",
                ["message"] = $"Terrain '{terrain.name}' info",
                ["size"] = new JObject { ["width"] = data.size.x, ["maxHeight"] = data.size.y, ["length"] = data.size.z },
                ["heightmapResolution"] = resolution,
                ["currentHeightRange"] = new JObject { ["min"] = minNorm * data.size.y, ["max"] = maxNorm * data.size.y },
                ["position"] = new JObject { ["x"] = terrain.transform.position.x, ["y"] = terrain.transform.position.y, ["z"] = terrain.transform.position.z }
            };
        }
    }
}
