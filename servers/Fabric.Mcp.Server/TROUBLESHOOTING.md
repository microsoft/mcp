# Troubleshooting Guide

This document provides practical troubleshooting steps for the Microsoft Fabric MCP Server. It focuses on verifiable solutions for common issues you might encounter when setting up or running the server locally.

## Quick Checklist
- Verify .NET 10.x SDK: `dotnet --version`
- Build the server: `dotnet build servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj`
- Test server startup: `dotnet run --project servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj -- --help`
- Verify available commands: `dotnet run --project servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj -- docs list-item-types`

## Common Issues

### HostAccessDeniedException: Host Access Is Not Allowed

`HostAccessDeniedException` indicates that a tool attempted to access host files, environment
information (including special folder paths), or processes when the server's host-access
policy prohibits it. HTTP transport denies these tool-time operations; command base classes
report the denial as `403 Forbidden`.

This is not an Azure or Fabric permission failure, and changing roles or filesystem permissions
will not fix it. Supply required values explicitly rather than relying on host defaults.
If the operation requires local files or programs, run it locally using stdio or select a
remote-capable tool that does not need host access. Tool developers must respect the injected
host services' access checks rather than bypassing them with platform APIs.

### .NET SDK Not Found
**Symptoms:** Errors about missing `Microsoft.NETCore.App` or incompatible framework.

**Verification:**
```bash
dotnet --version
dotnet --list-runtimes
```

**Resolution:**
- Install the latest .NET SDK LTS from https://dotnet.microsoft.com/download/dotnet
- Restart your terminal after installation
- Check `global.json` in repository root for any pinned SDK versions

### Build Issues
**Symptoms:** Build failures, missing resources, or server not exposing expected tools.

**Verification and Resolution:**
```bash
# Clean and rebuild
dotnet clean servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj --configuration Release
dotnet build servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj --configuration Release

# Verify resource files exist
ls tools/Fabric.Mcp.Tools.Docs/src/Resources/
```

**Common causes:**
- SDK version mismatch with `global.json`
- Missing resource files in `tools/Fabric.Mcp.Tools.Docs/src/Resources/`

### Server Starts But Tools Aren't Available
**Troubleshooting steps:**
1. **Verify server startup:**
   ```bash
   dotnet run --project servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj -- --help
   ```

2. **Test available commands:**
   ```bash
   # List available item types
   dotnet run --project servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj -- docs list-item-types
   
   # Get item type details
   dotnet run --project servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj -- docs item-api-spec --item-type notebook
   ```

3. **Check MCP client configuration** matches your server setup
4. **Review MCP client logs** for connection issues

> **Important:** Always verify command availability with `--help` before using. Command flags and subcommands are code-driven and may vary between builds.

## VS Code Integration Issues

### 128-Tool Limit Issue

VS Code Copilot has a 128-tool limit per request. The Fabric MCP Server is designed to stay well within this limit by organizing tools into logical groups.

**Tool count:** `namespace` mode exposes one tool per area, well below the limit. `all` mode exposes every tool individually, which uses much more of the limit.

If you're hitting the limit with multiple MCP servers, prefer one of the following approaches:

**Option 1: Use namespace mode (recommended)**
- Configure the server with `--mode namespace` instead of `--mode all` to group tools into areas and reduce tool count:
```json
{
  "servers": {
    "Fabric MCP (namespace mode)": {
      "command": "/path/to/fabmcp",
      "args": ["server", "start", "--mode", "namespace"]
    }
  }
}
```

**Option 2: Use server commands to retrieve specific context**
- Instead of exposing all item types at once, use the server's `docs` commands to fetch an item type's OpenAPI or examples on-demand (for example, use `docs list-item-types` to discover item types and `docs item-api-spec --item-type <name>` to fetch an item type's spec).

**Option 3: Client-side filtering or multiple custom agents**
- Use client-side grouping or separate custom agents to restrict the number of tools presented to the assistant for a given task.

> Key point: avoid relying on unverified CLI flags in documentation. Confirm available commands for your build with `--help` and prefer code-driven commands such as `docs list-item-types` and `docs item-api-spec --item-type <name>` for reproducible automation.

### VS Code only shows a subset of tools available

The Fabric MCP Server provides different tool sets based on configuration:

- **`namespace` mode**: One tool per area that routes to that area's tools (the default when `--mode` isn't set)
- **`all` mode**: Every tool individually
- **`single` mode**: One tool that routes to every area

Verify your MCP configuration matches your expectations.

### VS Code Cache Problems

If you encounter issues with stale configurations:

1. **Reload VS Code window:**
   - Press Ctrl+Shift+P (or Cmd+Shift+P on macOS)
   - Select "Developer: Reload Window"

2. **Clear VS Code caches:**
   ```bash
   # Windows (Command Prompt)
   rmdir /s "%APPDATA%\Code\Cache"
   rmdir /s "%APPDATA%\Code\CachedData"
   
   # macOS
   rm -rf ~/Library/Application\ Support/Code/Cache
   rm -rf ~/Library/Application\ Support/Code/CachedData
   
   # Linux  
   rm -rf ~/.config/Code/Cache
   rm -rf ~/.config/Code/CachedData
   ```

## MCP Configuration Issues

### Invalid Configuration Examples

**Common configuration errors:**

1. **Published executable setup:**
   ```json
   // ❌ Wrong - missing server start command
   {
     "command": "/path/to/fabmcp"
   }
   
   // ✅ Correct - includes server start arguments
   {
     "command": "/path/to/fabmcp",
     "args": ["server", "start", "--mode", "all"]
   }
   ```

2. **Development (source) setup:**
   ```json
   // ❌ Wrong - missing --project flag
   {
     "command": "dotnet",
     "args": ["run", "servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj", "--", "server", "start"]
   }
   
   // ✅ Correct - includes --project flag
   {
     "command": "dotnet",
     "args": ["run", "--project", "servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj", "--", "server", "start"]
   }
   ```

### Path Resolution Problems

**Issue:** Server fails to start with path-related errors.

**Resolution:**
1. **Use absolute paths** in MCP configuration
2. **Verify working directory** is correct  
3. **Check file permissions** on the executable/project files

**Example with absolute paths:**
```json
{
  "servers": {
    "Fabric MCP": {
      "command": "dotnet",
      "args": [
        "run",
        "--project", 
        "/full/path/to/servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj",
        "--",
        "server",
        "start"
      ]
    }
  }
}
```

### Permission Denied Errors

**On Unix-like systems (Linux/macOS):**
```bash
# Clean and rebuild if permissions seem corrupted
dotnet clean servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj --configuration Release
dotnet build servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj --configuration Release

# Make executable if using published binary
chmod +x servers/Fabric.Mcp.Server/src/bin/Release/{your-rid}/publish/fabmcp
```

**Verification:**
- Confirm resource files exist: `ls tools/Fabric.Mcp.Tools.Docs/src/Resources/`
- Test server startup with `--help` flag

## Diagnostics and Logging
**Environment information for bug reports:**
```bash
dotnet --info
uname -a  # Platform information
```

**Enable verbose logging:**
- Check `server start --help` for supported logging options
- Set environment variables if supported by your build

## Fabric-Specific Commands

### Listing Available Item Types
To see what Fabric item types are available in your build:

```bash
# List all item types  
dotnet run --project servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj -- docs list-item-types

# Get specific item type details
dotnet run --project servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj -- docs item-api-spec --item-type notebook

# Get platform APIs
dotnet run --project servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj -- docs platform-api-spec
```

> **Note:** Always verify commands with `--help` first. Available commands are code-driven and may change between builds.

## Filing Bug Reports

When opening an issue, include:

- **System information:**
  - Operating system and version
  - `dotnet --version` output
  - `dotnet --info` output

- **Configuration details:**
  - MCP client type and version (VS Code extension, Claude Desktop, etc.)
  - Your MCP configuration (redact sensitive paths)
  - Exact command used to start the server

- **Error details:**
  - Server output and logs
  - Full stack traces if present
  - Steps to reproduce the issue

**Example useful command output:**
```bash
# Include this output in your bug report
dotnet --version
dotnet run --project servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj -- --help
dotnet run --project servers/Fabric.Mcp.Server/src/Fabric.Mcp.Server.csproj -- docs list-item-types
```

---

> **Note:** This guide focuses on practical, verifiable troubleshooting steps. For additional MCP implementation patterns, consult the [official MCP documentation](https://modelcontextprotocol.io).