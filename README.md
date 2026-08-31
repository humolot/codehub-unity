# CodeHub MCP Unity Server

MCP server that lets an AI assistant control the Unity Editor — create GameObjects, edit components, run tests, manage packages, execute menu items, and more.

Maintained by [GBX Studios](https://gbxstudios.com) for use with [CodeHub](https://gbxstudios.com). Based on [mcp-unity](https://github.com/CoderGamester/mcp-unity) by CoderGamester (MIT licensed — see [LICENSE.md](LICENSE.md)).

## Install

This package is referenced locally in `Packages/manifest.json`:

```json
"com.gbxstudios.codehub-mcp-unity": "file:D:/gbx-studios/mcp-unity"
```

Unity resolves it automatically on the next domain reload — no manual npm install needed for the Editor side.

## Use

Open **Tools → MCP Unity → Server Window** inside Unity to start the server, see connection status, and copy the MCP config JSON for whichever client you're connecting from (e.g. CodeHub Desktop).

## Tools

`execute_menu_item`, `select_gameobject`, `update_gameobject`, `update_component`, `add_package`, `run_tests`, `send_console_log`, `add_asset_to_scene`, `recompile_scripts`, plus scene/hierarchy management (create, load, save, unload) and GameObject transforms (move, rotate, scale, reparent, duplicate, delete).

## Resources

`unity://menu-items`, `unity://hierarchy`, `unity://gameobject/{id}`, `unity://logs`, `unity://packages`, `unity://assets`, `unity://tests/{testMode}`
