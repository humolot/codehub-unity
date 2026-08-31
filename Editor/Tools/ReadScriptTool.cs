using System;
using System.IO;
using UnityEngine;
using Newtonsoft.Json.Linq;
using McpUnity.Utils;

namespace McpUnity.Tools
{
    /// <summary>
    /// Tool for reading a C# script's current content by its asset path —
    /// companion to WriteScriptTool.
    /// </summary>
    public class ReadScriptTool : McpToolBase
    {
        public ReadScriptTool()
        {
            Name = "read_script";
            Description = "Reads the full text content of a C# script by its asset path";
        }

        public override JObject Execute(JObject parameters)
        {
            string path = parameters["path"]?.ToObject<string>();

            if (string.IsNullOrEmpty(path))
            {
                return McpUnitySocketHandler.CreateErrorResponse(
                    "Required parameter 'path' not provided",
                    "validation_error"
                );
            }

            string fullPath = Path.Combine(Application.dataPath, "..", path);

            if (!File.Exists(fullPath))
            {
                return McpUnitySocketHandler.CreateErrorResponse(
                    $"No script found at '{path}'",
                    "not_found_error"
                );
            }

            try
            {
                string content = File.ReadAllText(fullPath);

                return new JObject
                {
                    ["success"] = true,
                    ["type"] = "text",
                    ["content"] = content,
                    ["path"] = path
                };
            }
            catch (Exception ex)
            {
                return McpUnitySocketHandler.CreateErrorResponse(
                    $"Error reading script: {ex.Message}",
                    "script_read_error"
                );
            }
        }
    }
}
