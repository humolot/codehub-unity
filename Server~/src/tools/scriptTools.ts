import { McpServer } from "@modelcontextprotocol/sdk/server/mcp.js";
import { McpUnity } from "../unity/mcpUnity.js";
import { McpUnityError, ErrorType } from "../utils/errors.js";
import * as z from "zod";
import { Logger } from "../utils/logger.js";

/**
 * write_script — the gap that sent the AI in circles calling
 * execute_menu_item("Assets/Create/C# Script") over and over: that menu
 * item only creates an empty file in rename mode, with no way to fill in
 * the actual code. This tool lets the AI create a new script with real
 * content, or overwrite an existing one, in one call.
 */
const writeToolName = "write_script";
const writeToolDescription =
  "Creates a new C# script with the given content, or overwrites an existing one. Automatically creates missing folders and refreshes the AssetDatabase so Unity picks up the change.";

const writeParamsSchema = z.object({
  path: z
    .string()
    .describe(
      "Asset path for the script, e.g. 'Assets/Scripts/PingPongMover.cs'. Must start with 'Assets/' and end with '.cs'."
    ),
  content: z.string().describe("The full C# source code for the script."),
  overwrite: z
    .boolean()
    .optional()
    .describe(
      "Whether to overwrite the file if it already exists (default: true). Set to false to fail instead of silently replacing an existing script."
    ),
});

export function registerWriteScriptTool(
  server: McpServer,
  mcpUnity: McpUnity,
  logger: Logger
) {
  logger.info(`Registering tool: ${writeToolName}`);

  server.tool(
    writeToolName,
    writeToolDescription,
    writeParamsSchema.shape,
    async (params: any) => {
      try {
        logger.info(`Executing tool: ${writeToolName}`, { path: params.path });
        const result = await writeToolHandler(mcpUnity, params);
        logger.info(`Tool execution successful: ${writeToolName}`);
        return result;
      } catch (error) {
        logger.error(`Tool execution failed: ${writeToolName}`, error);
        throw error;
      }
    }
  );
}

async function writeToolHandler(mcpUnity: McpUnity, params: any) {
  if (!params.path) {
    throw new McpUnityError(ErrorType.VALIDATION, "'path' must be provided");
  }
  if (typeof params.content !== "string") {
    throw new McpUnityError(ErrorType.VALIDATION, "'content' must be provided");
  }
  if (!params.path.startsWith("Assets/") || !params.path.endsWith(".cs")) {
    throw new McpUnityError(
      ErrorType.VALIDATION,
      "'path' must start with 'Assets/' and end with '.cs'"
    );
  }

  const response = await mcpUnity.sendRequest({
    method: writeToolName,
    params,
  });

  if (!response.success) {
    throw new McpUnityError(
      ErrorType.TOOL_EXECUTION,
      response.message || "Failed to write script"
    );
  }

  return {
    content: [
      {
        type: response.type,
        text: response.message || "Successfully wrote script",
      },
    ],
    data: {
      path: response.path,
      created: response.created,
    },
  };
}

/**
 * read_script — companion to write_script, for reading a script's current
 * content back (e.g. before editing it, or to verify a write succeeded).
 */
const readToolName = "read_script";
const readToolDescription = "Reads the full text content of a C# script by its asset path.";

const readParamsSchema = z.object({
  path: z
    .string()
    .describe("Asset path of the script to read, e.g. 'Assets/Scripts/PingPongMover.cs'."),
});

export function registerReadScriptTool(
  server: McpServer,
  mcpUnity: McpUnity,
  logger: Logger
) {
  logger.info(`Registering tool: ${readToolName}`);

  server.tool(
    readToolName,
    readToolDescription,
    readParamsSchema.shape,
    async (params: any) => {
      try {
        logger.info(`Executing tool: ${readToolName}`, { path: params.path });
        const result = await readToolHandler(mcpUnity, params);
        logger.info(`Tool execution successful: ${readToolName}`);
        return result;
      } catch (error) {
        logger.error(`Tool execution failed: ${readToolName}`, error);
        throw error;
      }
    }
  );
}

async function readToolHandler(mcpUnity: McpUnity, params: any) {
  if (!params.path) {
    throw new McpUnityError(ErrorType.VALIDATION, "'path' must be provided");
  }

  const response = await mcpUnity.sendRequest({
    method: readToolName,
    params,
  });

  if (!response.success) {
    throw new McpUnityError(
      ErrorType.TOOL_EXECUTION,
      response.message || "Failed to read script"
    );
  }

  return {
    content: [
      {
        type: response.type,
        text: response.content ?? "",
      },
    ],
    data: {
      path: response.path,
    },
  };
}
