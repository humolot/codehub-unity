import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { McpUnity } from "../unity/mcpUnity.js";
import { McpUnityError, ErrorType } from "../utils/errors.js";
import * as z from "zod";
import { Logger } from "../utils/logger.js";

const positionSchema = z
  .object({
    x: z.number().optional(),
    y: z.number().optional(),
    z: z.number().optional(),
  })
  .optional()
  .describe("World-space position for the new terrain's origin corner (default: 0,0,0).");

const regionSchema = z
  .object({
    xMin: z.number().min(0).max(1).optional(),
    xMax: z.number().min(0).max(1).optional(),
    zMin: z.number().min(0).max(1).optional(),
    zMax: z.number().min(0).max(1).optional(),
  })
  .optional()
  .describe(
    "Normalized region (0..1 across the terrain) to restrict the operation to. Omit to affect the whole terrain."
  );

// ---------------------------------------------------------------------
// create_terrain
// ---------------------------------------------------------------------
const createToolName = "create_terrain";
const createToolDescription =
  "Creates a new flat Terrain GameObject with a saved TerrainData asset. Use sculpt_terrain afterwards to add hills, slopes, or flatten specific areas.";

const createParamsSchema = z.object({
  name: z.string().optional().describe("Name for the terrain GameObject (default: 'Terrain')."),
  width: z.number().optional().describe("Terrain width in world units, X axis (default: 500)."),
  length: z.number().optional().describe("Terrain length in world units, Z axis (default: 500)."),
  height: z
    .number()
    .optional()
    .describe("Maximum terrain height in world units, Y axis — the ceiling sculpt_terrain heights are relative to (default: 200)."),
  heightmapResolution: z
    .number()
    .optional()
    .describe("Heightmap resolution — must be 2^n+1 (e.g. 129, 257, 513, 1025). Default: 513."),
  folderPath: z.string().optional().describe("Folder to save the TerrainData asset into (default: 'Assets/Terrains')."),
  position: positionSchema,
});

export function registerCreateTerrainTool(server: McpServer, mcpUnity: McpUnity, logger: Logger) {
  logger.info(`Registering tool: ${createToolName}`);

  server.tool(createToolName, createToolDescription, createParamsSchema.shape, async (params: any) => {
    try {
      logger.info(`Executing tool: ${createToolName}`, params);
      const result = await createToolHandler(mcpUnity, params);
      logger.info(`Tool execution successful: ${createToolName}`);
      return result;
    } catch (error) {
      logger.error(`Tool execution failed: ${createToolName}`, error);
      throw error;
    }
  });
}

async function createToolHandler(mcpUnity: McpUnity, params: any) {
  const response = await mcpUnity.sendRequest({ method: createToolName, params });

  if (!response.success) {
    throw new McpUnityError(ErrorType.TOOL_EXECUTION, response.message || "Failed to create terrain");
  }

  return {
    content: [{ type: response.type, text: response.message || "Successfully created terrain" }],
    data: { instanceId: response.instanceId, terrainDataPath: response.terrainDataPath },
  };
}

// ---------------------------------------------------------------------
// sculpt_terrain
// ---------------------------------------------------------------------
const sculptToolName = "sculpt_terrain";
const sculptToolDescription =
  "Sculpts an existing terrain's heightmap. Operations: 'flatten' (set a region to a flat height — straights/plains), " +
  "'hills' (procedural Perlin-noise hills — rolling terrain), 'ramp' (a linear slope between two heights along X or Z — climbs/descents), " +
  "'smooth' (averages existing heights to soften harsh edges). Call get_terrain_info first if you need the terrain's size/height range.";

const sculptParamsSchema = z.object({
  idOrName: z.string().describe("Instance ID, name, or hierarchical path of the terrain GameObject."),
  operation: z.enum(["flatten", "hills", "ramp", "smooth"]).describe("Which sculpting operation to apply."),
  region: regionSchema,
  // flatten
  targetHeight: z.number().optional().describe("[flatten] World-space height to flatten the region to."),
  // hills
  amplitude: z.number().optional().describe("[hills] World-space height variation added on top of existing terrain (default: 20)."),
  frequency: z.number().optional().describe("[hills] Noise frequency — smaller values make larger, rolling hills; larger values make smaller, bumpier hills (default: 0.02)."),
  octaves: z.number().optional().describe("[hills] Number of noise layers for added detail, 1-8 (default: 4)."),
  seed: z.number().optional().describe("[hills] Seed for varying the noise pattern (default: 0)."),
  // ramp
  fromHeight: z.number().optional().describe("[ramp] World-space height at the start of the slope."),
  toHeight: z.number().optional().describe("[ramp] World-space height at the end of the slope."),
  axis: z.enum(["x", "z"]).optional().describe("[ramp] Direction the slope runs along (default: 'x')."),
  // smooth
  iterations: z.number().optional().describe("[smooth] How many smoothing passes to apply, 1-10 (default: 1)."),
});

export function registerSculptTerrainTool(server: McpServer, mcpUnity: McpUnity, logger: Logger) {
  logger.info(`Registering tool: ${sculptToolName}`);

  server.tool(sculptToolName, sculptToolDescription, sculptParamsSchema.shape, async (params: any) => {
    try {
      logger.info(`Executing tool: ${sculptToolName}`, { idOrName: params.idOrName, operation: params.operation });
      const result = await sculptToolHandler(mcpUnity, params);
      logger.info(`Tool execution successful: ${sculptToolName}`);
      return result;
    } catch (error) {
      logger.error(`Tool execution failed: ${sculptToolName}`, error);
      throw error;
    }
  });
}

async function sculptToolHandler(mcpUnity: McpUnity, params: any) {
  const response = await mcpUnity.sendRequest({ method: sculptToolName, params });

  if (!response.success) {
    throw new McpUnityError(ErrorType.TOOL_EXECUTION, response.message || "Failed to sculpt terrain");
  }

  return {
    content: [{ type: response.type, text: response.message || "Successfully sculpted terrain" }],
    data: { region: response.region },
  };
}

// ---------------------------------------------------------------------
// get_terrain_info
// ---------------------------------------------------------------------
const infoToolName = "get_terrain_info";
const infoToolDescription = "Retrieves a terrain's size, heightmap resolution, and current min/max height.";

const infoParamsSchema = z.object({
  idOrName: z.string().describe("Instance ID, name, or hierarchical path of the terrain GameObject."),
});

export function registerGetTerrainInfoTool(server: McpServer, mcpUnity: McpUnity, logger: Logger) {
  logger.info(`Registering tool: ${infoToolName}`);

  server.tool(infoToolName, infoToolDescription, infoParamsSchema.shape, async (params: any) => {
    try {
      logger.info(`Executing tool: ${infoToolName}`, params);
      const result = await infoToolHandler(mcpUnity, params);
      logger.info(`Tool execution successful: ${infoToolName}`);
      return result;
    } catch (error) {
      logger.error(`Tool execution failed: ${infoToolName}`, error);
      throw error;
    }
  });
}

async function infoToolHandler(mcpUnity: McpUnity, params: any) {
  const response = await mcpUnity.sendRequest({ method: infoToolName, params });

  if (!response.success) {
    throw new McpUnityError(ErrorType.TOOL_EXECUTION, response.message || "Failed to get terrain info");
  }

  return {
    content: [{ type: response.type, text: JSON.stringify(response, null, 2) }],
    data: response,
  };
}
