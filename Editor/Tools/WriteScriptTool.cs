using System;
using System.IO;
using UnityEngine;
using UnityEditor;
using Newtonsoft.Json.Linq;
using McpUnity.Utils;

namespace McpUnity.Tools
{
    /// <summary>
    /// Tool for creating or overwriting a C# script with real content — fills the
    /// gap left by execute_menu_item("Assets/Create/C# Script"), which only
    /// creates an empty file in rename mode with no way to fill in code.
    /// </summary>
    public class WriteScriptTool : McpToolBase
    {
        public WriteScriptTool()
        {
            Name = "write_script";
            Description = "Creates a new C# script with the given content, or overwrites an existing one";
        }

        public override JObject Execute(JObject parameters)
        {
            string path = parameters["path"]?.ToObject<string>();
            string content = parameters["content"]?.ToObject<string>();
            bool overwrite = parameters["overwrite"]?.ToObject<bool?>() ?? true;

            if (string.IsNullOrEmpty(path))
            {
                return McpUnitySocketHandler.CreateErrorResponse(
                    "Required parameter 'path' not provided",
                    "validation_error"
                );
            }

            if (content == null)
            {
                return McpUnitySocketHandler.CreateErrorResponse(
                    "Required parameter 'content' not provided",
                    "validation_error"
                );
            }

            if (!path.StartsWith("Assets/") || !path.EndsWith(".cs"))
            {
                return McpUnitySocketHandler.CreateErrorResponse(
                    "'path' must start with 'Assets/' and end with '.cs'",
                    "validation_error"
                );
            }

            // path is project-relative (starts with "Assets/"); File I/O needs it
            // resolved against the project root, which is one level above Assets/.
            string fullPath = Path.Combine(Application.dataPath, "..", path);
            bool alreadyExists = File.Exists(fullPath);

            if (alreadyExists && !overwrite)
            {
                return McpUnitySocketHandler.CreateErrorResponse(
                    $"Script already exists at '{path}' and overwrite is false",
                    "already_exists_error"
                );
            }

            try
            {
                string folder = Path.GetDirectoryName(fullPath);
                if (!string.IsNullOrEmpty(folder) && !Directory.Exists(folder))
                {
                    Directory.CreateDirectory(folder);
                }

                File.WriteAllText(fullPath, content);
                AssetDatabase.ImportAsset(path);
                AssetDatabase.Refresh();

                McpLogger.LogInfo($"{(alreadyExists ? "Updated" : "Created")} script at '{path}'");

                return new JObject
                {
                    ["success"] = true,
                    ["type"] = "text",
                    ["message"] = $"Successfully {(alreadyExists ? "updated" : "created")} script at '{path}'",
                    ["path"] = path,
                    ["created"] = !alreadyExists
                };
            }
            catch (Exception ex)
            {
                return McpUnitySocketHandler.CreateErrorResponse(
                    $"Error writing script: {ex.Message}",
                    "script_write_error"
                );
            }
        }
    }
}
