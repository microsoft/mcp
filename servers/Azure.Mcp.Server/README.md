<!--
See eng\scripts\Process-PackageReadMe.ps1 for instruction on how to annotate this README.md for package specific output
-->
# <!-- remove-section: start nuget;vsix remove_azure_logo --><img height="36" width="36" src="https://cdn-dynmedia-1.microsoft.com/is/content/microsoftcorp/acom_social_icon_azure" alt="Microsoft Azure Logo" /> <!-- remove-section: end remove_azure_logo -->Azure MCP Server <!-- insert-section: nuget;vsix;npm;pypi {{ToolTitle}} -->
<!-- remove-section: start nuget;vsix;npm;pypi remove_note_ga -->
> [!NOTE]
> Azure MCP Server 2.0 is now [generally available](https://aka.ms/azmcp/2.0-ga).
<!-- remove-section: end remove_note_ga -->

<!-- insert-section: nuget;pypi {{MCPRepositoryMetadata}} -->

All Azure MCP tools in a single server. The Azure MCP Server implements the [MCP specification](https://modelcontextprotocol.io) to create a seamless connection between AI agents and Azure services. Azure MCP Server can be used alone or with the [GitHub Copilot for Azure extension](https://marketplace.visualstudio.com/items?itemName=ms-azuretools.vscode-azure-github-copilot) in VS Code.
<!-- remove-section: start nuget;vsix;npm;pypi remove_install_links -->
[![Install Azure MCP in VS Code](https://img.shields.io/badge/VS_Code-Install_Azure_MCP_Server-0098FF?style=flat-square&logo=visualstudiocode&logoColor=white)](https://vscode.dev/redirect?url=vscode:extension/ms-azuretools.vscode-azure-mcp-server) [![Install Azure MCP in VS Code Insiders](https://img.shields.io/badge/VS_Code_Insiders-Install_Azure_MCP_Server-24bfa5?style=flat-square&logo=visualstudiocode&logoColor=white)](https://vscode.dev/redirect?url=vscode-insiders:extension/ms-azuretools.vscode-azure-mcp-server) [![Install Azure MCP in Visual Studio 2026](https://img.shields.io/badge/Visual_Studio_2026-Install_Azure_MCP_Server-8D52F3?style=flat-square&logo=visualstudio&logoColor=white)](https://aka.ms/ghcp4a/vs2026) [![Install Azure MCP in Visual Studio 2022](https://img.shields.io/badge/Visual_Studio_2022-Install_Azure_MCP_Server-C16FDE?style=flat-square&logo=visualstudio&logoColor=white)](https://marketplace.visualstudio.com/items?itemName=github-copilot-azure.GitHubCopilotForAzure2022) [![Install Azure MCP Server](https://img.shields.io/badge/IntelliJ%20IDEA-Install%20Azure%20MCP%20Server-1495b1?style=flat-square&logo=intellijidea&logoColor=white)](https://plugins.jetbrains.com/plugin/8053) [![Install Azure MCP in Eclipse](https://img.shields.io/badge/Eclipse-Install_Azure_MCP_Server-b6ae1d?style=flat-square&logo=eclipse&logoColor=white)](https://marketplace.eclipse.org/content/azure-toolkit-eclipse)

[![GitHub](https://img.shields.io/badge/github-microsoft/mcp-blue.svg?style=flat-square&logo=github&color=2787B7)](https://github.com/microsoft/mcp)
[![GitHub Release](https://img.shields.io/github/v/release/microsoft/mcp?include_prereleases&filter=Azure.Mcp.*&style=flat-square&color=2787B7)](https://github.com/microsoft/mcp/releases?q=Azure.Mcp.Server-)
[![License](https://img.shields.io/badge/license-MIT-green?style=flat-square&color=2787B7)](https://github.com/microsoft/mcp/blob/main/LICENSE)
[![MCP Toplist](https://mcptoplist.com/badge/com.microsoft%2Fazure.svg)](https://mcptoplist.com/server/com.microsoft%2Fazure)

<!-- remove-section: end remove_install_links -->
## Table of Contents
- [Overview](#overview)
- [Local Setup](#local-setup)<!-- remove-section: start nuget;vsix;npm;pypi remove_installation_sub_sections -->
    - [Developer Tools](#developer-tools)
        - [VS Code (Recommended)](#vs-code-recommended)
        - [Visual Studio 2026](#visual-studio-2026)
        - [Visual Studio 2022](#visual-studio-2022)
        - [IntelliJ IDEA](#intellij-idea)
        - [Eclipse IDE](#eclipse-ide)
        - [Google Antigravity](#google-antigravity)
        - [Claude Code](#claude-code)
        - [Manual Setup](#manual-setup)
        - [GitHub Copilot CLI Configuration](#github-copilot-cli-configuration)
        - [GitHub Copilot SDK Configuration](#github-copilot-sdk-configuration)
    - [Package Manager](#package-manager)
        - [NuGet](#nuget)
        - [NPM](#npm)
        - [PyPI](#pypi)
        - [Docker](#docker)
        - [MCPB](#mcpb)<!-- remove-section: end remove_installation_sub_sections -->
- [Remote Setup](#remote-setup)
- [Usage](#usage)
    - [Getting Started](#getting-started)
    - [Sovereign Cloud Support](#sovereign-cloud-support)
    - [What can you do with the Azure MCP Server?](#what-can-you-do-with-the-azure-mcp-server)
    - [Complete List of Supported Azure Services](#complete-list-of-supported-azure-services)
- [Support and Reference](#support-and-reference)
    - [Documentation](#documentation)
    - [Feedback and Support](#feedback-and-support)
    - [Security](#security)
    - [Permissions and Risk](#permissions-and-risk)
    - [Data Collection](#data-collection)
    - [Compliance Responsibility](#compliance-responsibility)
    - [Third Party Components](#third-party-components)
    - [Export Control](#export-control)
    - [No Warranty / Limitation of Liability](#no-warranty--limitation-of-liability)
    - [Contributing](#contributing)
    - [Code of Conduct](#code-of-conduct)

# Overview

**Azure MCP Server** supercharges your agents with Azure context across numerous Azure services.

# Local Setup
<!-- insert-section: vsix {{- Install the [Azure MCP Server Visual Studio Code extension](https://marketplace.visualstudio.com/items?itemName=ms-azuretools.vscode-azure-mcp-server)}} -->
<!-- insert-section: vsix {{- Start (or Auto-Start) the MCP Server}} -->
<!-- insert-section: vsix {{   > **VS Code (version 1.103 or above):** You can now configure MCP servers to start automatically using the `chat.mcp.autostart` setting, instead of manually restarting them after configuration changes.}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{   #### **Enable Autostart**}} -->
<!-- insert-section: vsix {{   1. Open **Settings** in VS Code.}} -->
<!-- insert-section: vsix {{   2. Search for `chat.mcp.autostart`.}} -->
<!-- insert-section: vsix {{   3. Select **newAndOutdated** to automatically start MCP servers without manual refresh.}} -->
<!-- insert-section: vsix {{   4. You can also set this from the **refresh icon tooltip** in the Chat view, which also shows which servers will auto-start.}} -->
<!-- insert-section: vsix {{      ![VS Code MCP Autostart Tooltip](https://raw.githubusercontent.com/microsoft/mcp/main/servers/Azure.Mcp.Server/images/vsix/ToolTip.png)}}-->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{   #### **Manual Start (if autostart is off)**}} -->
<!-- insert-section: vsix {{   1. Open Command Palette (`Ctrl+Shift+P` / `Cmd+Shift+P`).}} -->
<!-- insert-section: vsix {{   2. Run `MCP: List Servers`.}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{      ![List Servers](https://raw.githubusercontent.com/microsoft/mcp/main/servers/Azure.Mcp.Server/images/vsix/ListServers.png)}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{   3. Select `Azure MCP Server ext`, then click **Start Server**.}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{      ![Select Server](https://raw.githubusercontent.com/microsoft/mcp/main/servers/Azure.Mcp.Server/images/vsix/SelectServer.png)}} -->
<!-- insert-section: vsix {{      ![Start Server](https://raw.githubusercontent.com/microsoft/mcp/main/servers/Azure.Mcp.Server/images/vsix/StartServer.png)}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{   4. **Check That It's Running**}} -->
<!-- insert-section: vsix {{      - Go to the **Output** tab in VS Code.}} -->
<!-- insert-section: vsix {{      - Look for log messages confirming the server started successfully.}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{      ![Output](https://raw.githubusercontent.com/microsoft/mcp/main/servers/Azure.Mcp.Server/images/vsix/Output.png)}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{- (Optional) Configure tools and behavior}} -->
<!-- insert-section: vsix {{    - Full options: control how tools are exposed and whether mutations are allowed:}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{       ```json}} -->
<!-- insert-section: vsix {{      // Server Mode: collapse per service (default), single tool, or expose every tool}} -->
<!-- insert-section: vsix {{      "azureMcp.serverMode": "namespace", // one of: "single" | "namespace" (default) | "all"}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{       // Filter which namespaces to expose}} -->
<!-- insert-section: vsix {{       "azureMcp.enabledServices": ["storage", "keyvault"],}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{       // Run the server in read-only mode (prevents write operations)}} -->
<!-- insert-section: vsix {{       "azureMcp.readOnly": false,}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{       // ⚠️ DANGEROUS: Disable SSRF protections for specific namespaces.}} -->
<!-- insert-section: vsix {{       // Only use this if you understand the security implications.}} -->
<!-- insert-section: vsix {{       // Forwards to --dangerously-disable-ssrf-protections-by-namespace.}} -->
<!-- insert-section: vsix {{       "azureMcp.dangerouslyDisableSsrfProtectionsByNamespace": ["storage"]}} -->
<!-- insert-section: vsix {{       ```}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{   - Changes take effect after restarting the Azure MCP server from the MCP: List Servers view. (Step 2)}} -->
<!-- insert-section: vsix {{    }} -->
<!-- insert-section: vsix {{You’re all set! Azure MCP Server is now ready to help you work smarter with Azure resources in VS Code.}} -->
<!-- remove-section: start vsix remove_entire_installation_sub_section -->
<!-- remove-section: start nuget;npm;pypi remove_ide_sub_section -->
Install Azure MCP Server using either an IDE extension or package manager. Choose one method below.

> [!IMPORTANT]
> Authenticate to Azure before running the Azure MCP server. See the [Authentication guide](https://github.com/microsoft/mcp/blob/main/docs/Authentication.md) for authentication methods and instructions.

## Developer Tools

Start using Azure MCP with your favorite IDE.  We recommend VS Code:

### VS Code (Recommended)
Compatible with both the [Stable](https://code.visualstudio.com/download) and [Insiders](https://code.visualstudio.com/insiders) builds of VS Code.

![Install Azure MCP Server Extension](images/install_azure_mcp_server_extension.gif)

1. Install the [Azure MCP Server](https://marketplace.visualstudio.com/items?itemName=ms-azuretools.vscode-azure-mcp-server) extension.
1. Sign in to Azure ([Command Palette](https://code.visualstudio.com/docs/getstarted/getting-started#_access-commands-with-the-command-palette): `Azure: Sign In`).

### Visual Studio 2026
1. Download [Visual Studio 2026](https://visualstudio.microsoft.com/) or [Visual Studio 2026 Insiders](https://visualstudio.microsoft.com/insiders/) and install using the **Visual Studio Installer**.
    - If Visual Studio 2026 is already installed, open the **Visual Studio Installer** and select the **Modify** button, which displays the available workloads.
1. On the Workloads tab, select **Azure and AI development** and select **GitHub Copilot**.
1. Click **install while downloading** to complete the installation.

For more information, visit [Install GitHub Copilot for Azure in Visual Studio 2026](https://aka.ms/ghcp4a/vs2026)

### Visual Studio 2022

From within Visual Studio 2022 install [GitHub Copilot for Azure (VS 2022)](https://marketplace.visualstudio.com/items?itemName=github-copilot-azure.GitHubCopilotForAzure2022):
1. Go to `Extensions | Manage Extensions...`
2. Switch to the `Browse` tab in `Extension Manager`
3. Search for `Github Copilot for Azure`
4. Click `Install`

### IntelliJ IDEA

1. Install either the [IntelliJ IDEA Ultimate](https://www.jetbrains.com/idea/download) or [IntelliJ IDEA Community](https://www.jetbrains.com/idea/download) edition.
1. Install the [GitHub Copilot](https://plugins.jetbrains.com/plugin/17718-github-copilot) plugin.
1. Install the [Azure Toolkit for Intellij](https://plugins.jetbrains.com/plugin/8053-azure-toolkit-for-intellij) plugin.

### Eclipse IDE

1. Install [Eclipse IDE](https://www.eclipse.org/downloads/packages/).
1. Install the [GitHub Copilot](https://marketplace.eclipse.org/content/github-copilot) plugin.
1. Install the [Azure Toolkit for Eclipse](https://marketplace.eclipse.org/content/azure-toolkit-eclipse) plugin.

### Google Antigravity

1. Install and open [Google Antigravity](https://antigravity.google/).
1. In the editor's agent side panel, select **...** > **MCP Servers** > **Manage MCP Servers** > **View raw config**.
1. Add Azure MCP Server to the `mcpServers` object in `mcp_config.json`:

     ```json
     {
         "mcpServers": {
             "azure-mcp-server": {
                 "command": "npx",
                 "args": ["-y", "@azure/mcp@latest", "server", "start"]
             }
         }
     }
     ```

Antigravity stores global configuration at `~/.gemini/config/mcp_config.json`. For workspace-only configuration, use `.agents/mcp_config.json`. For more information, see the [Google Antigravity MCP documentation](https://antigravity.google/docs/mcp).

### Claude Code

The Azure plugin packages the Azure MCP Server along with Azure-related agents and skills, bringing Azure integration to Claude Code in one installation.

1. Install [Claude Code](https://code.claude.com/).
1. Install the Azure plugin from Anthropic's official plugin marketplace by running the following command in Claude Code:
   ```
   /plugin install azure@claude-plugins-official
   ```

For more information on discovering and installing plugins, see the [Claude Code plugins documentation](https://code.claude.com/docs/en/discover-plugins).

### Manual Setup
Azure MCP Server can also be configured across other IDEs, CLIs, and MCP clients:

<details>
<summary>Manual setup instructions</summary>

Use one of the following options to configure your `mcp.json`:
<!-- remove-section: end remove_ide_sub_section -->
<!-- remove-section: start npm;pypi remove_dotnet_config_sub_section -->
<!-- remove-section: start nuget remove_dotnet_config_sub_header -->
#### Option 1: Configure using .NET tool (dnx)<!-- remove-section: end remove_dotnet_config_sub_header -->
- To use Azure MCP server from .NET, you must have the latest [.NET 10 SDK LTS](https://dotnet.microsoft.com/download/dotnet) installed. .NET 10 and later adds a command, dnx, which is used to download, install, and run the MCP server from [nuget.org](https://www.nuget.org).
To verify the .NET version, run the following command in the terminal: `dotnet --info`
-  Configure the `mcp.json` file with the following:

    ```json
    {
        "mcpServers": {
            "azure-mcp-server": {
                "command": "dnx",
                "args": [
                    "Azure.Mcp",
                    "--source",
                    "https://api.nuget.org/v3/index.json",
                    "--yes",
                    "--",
                    "azmcp",
                    "server",
                    "start"
                ],
                "type": "stdio"
            }
        }
    }
    ```
<!-- remove-section: end remove_dotnet_config_sub_section -->
<!-- remove-section: start nuget;pypi remove_node_config_sub_section -->
<!-- remove-section: start npm remove_node_config_sub_header -->
#### Option 2: Configure using Node.js (npm/npx)<!-- remove-section: end remove_node_config_sub_header -->
- To use Azure MCP server from node one must have Node.js (LTS) installed and available on your system PATH — this provides both `npm` and `npx`. We recommend the latest Node.js LTS version. To verify your installation run: `node --version`, `npm --version`, and `npx --version`.
-  Configure the `mcp.json` file with the following:

    ```json
    {
        "mcpServers": {
            "azure-mcp-server": {
            "command": "npx",
            "args": [
                "-y",
                "@azure/mcp@latest",
                "server",
                "start"
                ]
            }
        }
    }
    ```
<!-- remove-section: end remove_node_config_sub_section -->
<!-- remove-section: start nuget;npm remove_uvx_config_sub_section -->
<!-- remove-section: start pypi remove_pypi_config_sub_header -->
#### Option 3: Configure using Python (uvx)<!-- remove-section: end remove_pypi_config_sub_header -->
- To use Azure MCP server from Python, you must have [uv](https://docs.astral.sh/uv/getting-started/installation/) installed. uv is a fast Python package installer and resolver. To verify your installation run: `uv --version` and `uvx --version`.
-  Configure the `mcp.json` file with the following:

    ```json
    {
        "mcpServers": {
            "azure-mcp-server": {
                "command": "uvx",
                "args": [
                    "--from",
                    "msmcp-azure",
                    "azmcp",
                    "server",
                    "start"
                ]
            }
        }
    }
    ```
<!-- remove-section: end remove_uvx_config_sub_section -->
<!-- remove-section: start nuget remove_custom_client_config_table -->
**Note:** When manually configuring Visual Studio and Visual Studio Code, use `servers` instead of `mcpServers` as the root object.

**Client-Specific Configuration**
| IDE | File Location | Documentation Link |
|-----|---------------|-------------------|
| **VS Code** | `.vscode/mcp.json` (workspace)<br>`settings.json` (user) | [VS Code MCP Documentation](https://code.visualstudio.com/docs/copilot/chat/mcp-servers) |
| **Visual Studio** | `.mcp.json` (solution/workspace) | [Visual Studio MCP Setup](https://learn.microsoft.com/visualstudio/ide/mcp-servers?view=vs-2022) |
| **GitHub Copilot CLI** | `~/.copilot/mcp-config.json` | [Copilot CLI MCP Configuration](#github-copilot-cli-configuration) |
| **Claude Code** | `~/.claude.json` or `.mcp.json` (project) | [Claude Code MCP Configuration](https://code.claude.com/docs/en/mcp-quickstart#add-a-local-server) |
| **Eclipse IDE** | GitHub Copilot Chat -> Configure Tools -> MCP Servers  | [Eclipse MCP Documentation](https://docs.github.com/en/copilot/how-tos/provide-context/use-mcp/extend-copilot-chat-with-mcp#configuring-mcp-servers-in-eclipse) |
| **IntelliJ IDEA** | Built-in MCP server (2025.2+)<br>Settings > Tools > MCP Server | [IntelliJ MCP Documentation](https://www.jetbrains.com/help/ai-assistant/mcp.html) |
| **Google Antigravity** | `~/.gemini/config/mcp_config.json` (global)<br>`.agents/mcp_config.json` (workspace) | [Google Antigravity MCP Documentation](https://antigravity.google/docs/mcp) |
| **Cursor** | `~/.cursor/mcp.json` or `.cursor/mcp.json` | [Cursor MCP Documentation](https://docs.cursor.com/context/model-context-protocol) |
| **Windsurf** | `~/.codeium/windsurf/mcp_config.json` | [Windsurf Cascade MCP Integration](https://docs.windsurf.com/windsurf/cascade/mcp) |
| **Amazon Q Developer** | `~/.aws/amazonq/mcp.json` (global)<br>`.amazonq/mcp.json` (workspace) | [AWS Q Developer MCP Guide](https://docs.aws.amazon.com/amazonq/latest/qdeveloper-ug/qdev-mcp.html) |
| **Claude Desktop** | `~/.claude/claude_desktop_config.json` (macOS)<br>`%APPDATA%\Claude\claude_desktop_config.json` (Windows) | [Claude Desktop MCP Setup](https://support.claude.com/en/articles/10949351-getting-started-with-local-mcp-servers-on-claude-desktop) |
<!-- remove-section: end remove_custom_client_config_table -->
<!-- remove-section: start nuget;npm;pypi remove_package_manager_section -->
</details>

### GitHub Copilot CLI Configuration

[GitHub Copilot CLI](https://github.blog/changelog/2026-01-14-github-copilot-cli-enhanced-agents-context-management-and-new-ways-to-install/) supports MCP servers via the `/mcp` command.

<details>
<summary>GitHub Copilot CLI setup instructions</summary>

#### Add Azure MCP Server

1. In a Copilot CLI session, run `/mcp add` to open the MCP server configuration form.

2. Fill in the fields:

   | Field | Value |
   |-------|-------|
   | **Server Name** | `azure-mcp` |
   | **Server Type** | `1` (Local) |
   | **Command** | `npx -y @azure/mcp@latest server start` |
   | **Environment Variables** | *(leave blank - uses Azure CLI auth)* |
   | **Tools** | `*` |

   > **Alternative Command (using .NET):** `dotnet dnx Azure.Mcp server start`

3. Press **Ctrl+S** (or **Cmd+S** on macOS) to save the server configuration.

#### Verification

Verify the MCP server is configured by running:

```
/mcp show
```

You should see output similar to:

```
● MCP Server Configuration:
  • azure-mcp (local): Command: npx

Total servers: 1
Config file: ~/.copilot/mcp-config.json
```

#### Managing MCP Servers

- **List servers:** `/mcp show`
- **Remove a server:** `/mcp remove azure-mcp`
- **Get help:** `/mcp help`

</details>

### GitHub Copilot SDK Configuration

The [GitHub Copilot SDK](https://github.com/github/copilot-sdk) enables programmatic integration of Azure MCP tools into your applications across multiple languages.

<details>
<summary>GitHub Copilot SDK snippets</summary>

# Using GitHub Copilot SDK with Azure MCP

This guide explains how to configure the [GitHub Copilot SDK](https://github.com/github/copilot-sdk) to use Azure MCP (Model Context Protocol) tools for interacting with Azure resources.

## Overview

Azure MCP provides a set of tools that enable AI assistants to interact with Azure resources directly. When integrated with the Copilot SDK, you can build applications that leverage natural language to manage Azure subscriptions, resource groups, storage accounts, and more.

## Prerequisites

1. **GitHub Copilot CLI** - Install from [GitHub Copilot CLI](https://docs.github.com/en/copilot/github-copilot-in-the-cli)
2. **Azure MCP Server** - Available via npm: `@azure/mcp`
3. **Azure CLI** - Authenticated via `az login`
4. **Valid GitHub Copilot subscription**

### Install Azure MCP Server

```bash
# Option 1: Use npx (downloads on demand)
npx -y @azure/mcp@latest server start

# Option 2: Install globally (faster startup)
npm install -g @azure/mcp@latest
```

---

## Key Configuration Insight

> **Important:** MCP servers must be configured in the **session config** for tools to be available. The critical configuration is:

```json
{
  "mcp_servers": {
    "azure-mcp": {
      "type": "local",
      "command": "npx",
      "args": ["-y", "@azure/mcp@latest", "server", "start"],
      "tools": ["*"]
    }
  }
}
```

The `tools: ["*"]` parameter is essential - it enables all tools from the MCP server for the session.

---

## Python

### Installation

```bash
pip install github-copilot-sdk
```

### Configuration

```python
import asyncio
from copilot import CopilotClient
from copilot.generated.session_events import SessionEventType

async def main():
    # Initialize the Copilot client
    client = CopilotClient({
        "cli_args": [
            "--allow-all-tools",
            "--allow-all-paths",
        ]
    })

    await client.start()

    # Configure Azure MCP server in session config
    azure_mcp_config = {
        "azure-mcp": {
            "type": "local",
            "command": "npx",
            "args": ["-y", "@azure/mcp@latest", "server", "start"],
            "tools": ["*"],  # Enable all Azure MCP tools
        }
    }

    # Create session with MCP servers
    session = await client.create_session({
        "model": "gpt-4.1",  # Default model; BYOK can override
        "streaming": True,
        "mcp_servers": azure_mcp_config,
    })

    # Handle events
    def handle_event(event):
        if event.type == SessionEventType.ASSISTANT_MESSAGE_DELTA:
            if hasattr(event.data, 'delta_content') and event.data.delta_content:
                print(event.data.delta_content, end="", flush=True)
        elif event.type == SessionEventType.TOOL_EXECUTION_START:
            tool_name = getattr(event.data, 'tool_name', 'unknown')
            print(f"\n[TOOL: {tool_name}]")

    session.on(handle_event)

    # Send prompt
    await session.send_and_wait({
        "prompt": "List all resource groups in my Azure subscription"
    })

    await client.stop()

if __name__ == "__main__":
    asyncio.run(main())
```

---

## Node.js / TypeScript

### Installation

```bash
npm install @github/copilot-sdk
```

### Configuration (TypeScript)

```typescript
import { CopilotClient, SessionEventType } from '@github/copilot-sdk';

async function main() {
  // Initialize the Copilot client
  const client = new CopilotClient({
    cliArgs: [
      '--allow-all-tools',
      '--allow-all-paths',
    ]
  });

  await client.start();

  // Configure Azure MCP server in session config
  const azureMcpConfig = {
    'azure-mcp': {
      type: 'local' as const,
      command: 'npx',
      args: ['-y', '@azure/mcp@latest', 'server', 'start'],
      tools: ['*'],  // Enable all Azure MCP tools
    }
  };

  // Create session with MCP servers
  const session = await client.createSession({
    model: 'gpt-4.1',  // Default model; BYOK can override
    streaming: true,
    mcpServers: azureMcpConfig,
  });

  // Handle events
  session.on((event) => {
    if (event.type === SessionEventType.ASSISTANT_MESSAGE_DELTA) {
      if (event.data?.deltaContent) {
        process.stdout.write(event.data.deltaContent);
      }
    } else if (event.type === SessionEventType.TOOL_EXECUTION_START) {
      const toolName = event.data?.toolName || 'unknown';
      console.log(`\n[TOOL: ${toolName}]`);
    }
  });

  // Send prompt
  await session.sendAndWait({
    prompt: 'List all resource groups in my Azure subscription'
  });

  await client.stop();
}

main().catch(console.error);
```

---

## Go

### Installation

```bash
go get github.com/github/copilot-sdk/go
```

### Configuration

```go
package main

import (
    "context"
    "fmt"
    "log"

    copilot "github.com/github/copilot-sdk/go"
)

func main() {
    ctx := context.Background()

    // Initialize the Copilot client
    client, err := copilot.NewClient(copilot.ClientOptions{
        CLIArgs: []string{
            "--allow-all-tools",
            "--allow-all-paths",
        },
    })
    if err != nil {
        log.Fatal(err)
    }

    if err := client.Start(ctx); err != nil {
        log.Fatal(err)
    }
    defer client.Stop(ctx)

    // Configure Azure MCP server in session config
    azureMcpConfig := map[string]copilot.MCPServerConfig{
        "azure-mcp": {
            Type:    "local",
            Command: "npx",
            Args:    []string{"-y", "@azure/mcp@latest", "server", "start"},
            Tools:   []string{"*"}, // Enable all Azure MCP tools
        },
    }

    // Create session with MCP servers
    session, err := client.CreateSession(ctx, copilot.SessionConfig{
        Model:      "gpt-4.1",  // Default model; BYOK can override
        Streaming:  true,
        MCPServers: azureMcpConfig,
    })
    if err != nil {
        log.Fatal(err)
    }

    // Handle events
    session.OnEvent(func(event copilot.SessionEvent) {
        switch event.Type {
        case copilot.AssistantMessageDelta:
            if event.Data.DeltaContent != "" {
                fmt.Print(event.Data.DeltaContent)
            }
        case copilot.ToolExecutionStart:
            fmt.Printf("\n[TOOL: %s]\n", event.Data.ToolName)
        }
    })

    // Send prompt
    err = session.SendAndWait(ctx, copilot.Message{
        Prompt: "List all resource groups in my Azure subscription",
    })
    if err != nil {
        log.Fatal(err)
    }
}
```

---

## .NET

### Installation

```bash
dotnet add package GitHub.Copilot.SDK
```

### Configuration (C#)

```csharp
using GitHub.Copilot.SDK;
using GitHub.Copilot.SDK.Models;

class Program
{
    static async Task Main(string[] args)
    {
        // Initialize the Copilot client
        var client = new CopilotClient(new CopilotClientOptions
        {
            CliArgs = new[] { "--allow-all-tools", "--allow-all-paths" }
        });

        await client.StartAsync();

        // Configure Azure MCP server in session config
        var azureMcpConfig = new Dictionary<string, MCPServerConfig>
        {
            ["azure-mcp"] = new MCPServerConfig
            {
                Type = "local",
                Command = "npx",
                Args = new[] { "-y", "@azure/mcp@latest", "server", "start" },
                Tools = new[] { "*" }  // Enable all Azure MCP tools
            }
        };

        // Create session with MCP servers
        var session = await client.CreateSessionAsync(new SessionConfig
        {
            Model = "gpt-4.1",  // Default model; BYOK can override
            Streaming = true,
            McpServers = azureMcpConfig
        });

        // Handle events
        session.OnEvent += (sender, e) =>
        {
            switch (e.Type)
            {
                case SessionEventType.AssistantMessageDelta:
                    if (!string.IsNullOrEmpty(e.Data?.DeltaContent))
                    {
                        Console.Write(e.Data.DeltaContent);
                    }
                    break;
                case SessionEventType.ToolExecutionStart:
                    Console.WriteLine($"\n[TOOL: {e.Data?.ToolName}]");
                    break;
            }
        };

        // Send prompt
        await session.SendAndWaitAsync(new Message
        {
            Prompt = "List all resource groups in my Azure subscription"
        });

        await client.StopAsync();
    }
}
```

---

> **Note:** If startup is slow, use a pinned version (`@azure/mcp@2.0.0-beta.13` instead of `@latest`) or install globally (`npm install -g @azure/mcp@latest`).

</details>

## Package Manager
Package manager installation offers several advantages over IDE-specific setup, including centralized dependency management, CI/CD integration, support for headless/server environments, version control, and project portability.

Install Azure MCP Server via a package manager:

### NuGet

Install the .NET Tool: [Azure.Mcp](https://www.nuget.org/packages/Azure.Mcp).

```bash
dotnet tool install Azure.Mcp
```
or
```bash
dotnet tool install Azure.Mcp --version <version>
```

### NPM

Install the Node.js package: [@azure/mcp](https://www.npmjs.com/package/@azure/mcp).

**Local installation (recommended):**

```bash
npm install @azure/mcp@latest
```

**Install a specific version:**

```bash
npm install @azure/mcp@<version>
```

**Run a command without installing (using npx):**

```bash
npx -y @azure/mcp@latest [command]
```
For example,

Start a server
```bash
npx -y @azure/mcp@latest server start
```

List tools
```bash
npx -y @azure/mcp@latest tools list
```

<details>
<summary>Additional instructions</summary>

**When to use local vs global installation:**

-   **Local (recommended):** Install in the project directory for project-specific tooling, CI/CD pipelines, or when using mcp.json configuration.
-   **Global:** Install system-wide to run `azmcp` commands directly from any terminal.

**Troubleshooting:**
To troubleshoot [@azure/mcp](https://www.npmjs.com/package/@azure/mcp) package (or respective binaries) installation, review the [troubleshooting guide](https://github.com/microsoft/mcp/blob/main/eng/npm/TROUBLESHOOTING.md).

**Architecture:**
To understand how platform-specific binaries are installed with @azure/mcp, review the [wrapper binaries architecture](https://github.com/microsoft/mcp/blob/main/eng/npm/wrapperBinariesArchitecture.md).

</details>

### PyPI

Install the Python package: [msmcp-azure](https://pypi.org/project/msmcp-azure/).

The Python package is a small launcher. On first use, it downloads the matching server version for your OS and architecture from the official `microsoft/mcp` GitHub Release, verifies SHA-256 integrity, and caches the executable and its dependencies. Later runs use the verified cache and can work offline. The first run requires network access to GitHub and a writable cache directory; set `AZURE_MCP_CACHE_DIR` to override the default per-user cache location. See [PyPI launcher documentation](https://github.com/microsoft/mcp/blob/main/eng/pypi/README.md) for cache locations and offline provisioning.

If your organization blocks GitHub downloads, set `AZURE_MCP_DOWNLOAD_BASE_URL` to an organization-approved HTTPS mirror of the unchanged release ZIPs. Version pinning and integrity verification remain enforced. See [download mirror configuration](https://github.com/microsoft/mcp/blob/main/eng/pypi/README.md#download-mirrors) for URL layout, examples, and certificate troubleshooting.

**Run directly without installation (using uvx - recommended):**

```bash
uvx --from msmcp-azure azmcp server start
```

**Install as a global tool (using pipx):**

```bash
pipx install msmcp-azure
```

**Install using pip:**

```bash
pip install msmcp-azure
```

**Install a specific version:**

```bash
pip install msmcp-azure==<version>
```

<details>
<summary>Additional instructions</summary>

**When to use uvx vs pipx vs pip:**

-   **uvx (recommended):** Run directly without installation. Best for MCP server usage where you want the latest version without managing installations.
-   **pipx:** Install as an isolated global tool. Best when you want a persistent installation that doesn't interfere with other Python projects.
-   **pip:** Install in the current Python environment. Best for integration into existing Python projects or virtual environments.

**Prerequisites:**

-   [uv](https://docs.astral.sh/uv/getting-started/installation/) for `uvx` commands
-   Python 3.10+ for `pip` or `pipx` installation

</details>

### Docker

Run the Azure MCP server as a Docker container for easy deployment and isolation. The container image is available at [mcr.microsoft.com/azure-sdk/azure-mcp](https://mcr.microsoft.com/artifact/mar/azure-sdk/azure-mcp).

<details>
<summary>Docker instructions</summary>

#### Create an env file with Azure credentials

1. Create a `.env` file with Azure credentials ([see EnvironmentCredential options](https://learn.microsoft.com/dotnet/api/azure.identity.environmentcredential)):

```bash
AZURE_TENANT_ID={YOUR_AZURE_TENANT_ID}
AZURE_CLIENT_ID={YOUR_AZURE_CLIENT_ID}
AZURE_CLIENT_SECRET={YOUR_AZURE_CLIENT_SECRET}
```

#### Configure MCP client to use Docker

2. Add or update existing `mcp.json`. Replace `/full/path/to/.env` with the actual `.env` file path.

```json
{
    "mcpServers": {
        "azure-mcp-server": {
            "command": "docker",
            "args": [
                "run",
                "-i",
                "--rm",
                "--env-file",
                "/full/path/to/.env",
                "mcr.microsoft.com/azure-sdk/azure-mcp:latest"
            ]
        }
    }
}
```
</details>

To use Azure Entra ID, review the [troubleshooting guide](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/TROUBLESHOOTING.md#using-azure-entra-id-with-docker).

### MCPB

MCP Bundles (`.mcpb`) are portable versions of MCP servers that can be installed directly into clients like [Claude Desktop](https://claude.com/download). We produce an `.mcpb` file for each supported platform (Windows, macOS, Linux) and architecture (x64, ARM64). The `.mcpb` file contains the server binary and all dependencies, so it can be installed without Node.js or .NET.

<details>
<summary>MCPB installation instructions</summary>

#### Download

Download the `.mcpb` file for your platform/architecture from **Assets** section of the latest release in our [GitHub Releases](https://github.com/microsoft/mcp/releases?q=Azure.Mcp.Server-) page:

|           | Windows | macOS | Linux |
|-----------|---------|-------|-------|
| **x64**   | `Azure.Mcp.Server-win-x64.mcpb` | `Azure.Mcp.Server-osx-x64.mcpb` | `Azure.Mcp.Server-linux-x64.mcpb` |
| **ARM64** | `Azure.Mcp.Server-win-arm64.mcpb` | `Azure.Mcp.Server-osx-arm64.mcpb` | `Azure.Mcp.Server-linux-arm64.mcpb` |

#### Install

##### Claude Desktop

- **Option 1 (Recommended):** Drag the downloaded `.mcpb` file into the Claude Desktop app window to install it. **This is the easiest method ✅.**
- **Option 2:**
    1. Open the hamburger menu on the top left of the Claude Desktop app.
    2. Go to **File** > **Settings** > **Extensions** > **Advanced Settings** > **Install Extension**
    3. Select the downloaded `.mcpb` file and click **Preview**.
    4. Click **Install** in the preview window to add the Azure MCP Server to Claude Desktop.
- **Option 3:** Set Claude Desktop to be the default application for `.mcpb` files on your computer. Then, double-click on the downloaded `.mcpb` file and Claude Desktop will automatically install the bundle.

#### Configure

After installing, open the extension's settings in your client (in Claude Desktop: **Settings** > **Extensions** > **Azure MCP Server** > **Configure**). Each setting maps to a server option or environment variable:

| Setting | Maps to | Default | Sensitive |
|---------|---------|---------|-----------|
| Entra Tenant ID | `AZURE_TENANT_ID` | _(empty)_ | |
| Entra Client ID | `AZURE_CLIENT_ID` | _(empty)_ | |
| Entra Client Secret | `AZURE_CLIENT_SECRET` | _(empty)_ | ✅ |
| Azure Subscription ID | `AZURE_SUBSCRIPTION_ID` | _(empty)_ | |
| Azure Token Credentials | `AZURE_TOKEN_CREDENTIALS` | _(empty)_ | |
| Azure Cloud Environment | `AZURE_CLOUD` | _(empty, public cloud)_ | |
| Collect Telemetry | `AZURE_MCP_COLLECT_TELEMETRY` | `true` | |
| Collect Microsoft Telemetry | `AZURE_MCP_COLLECT_TELEMETRY_MICROSOFT` | `true` | |
| Only Use Broker Credential | `AZURE_MCP_ONLY_USE_BROKER_CREDENTIAL` | `false` | |
| Enable OTLP Exporter | `AZURE_MCP_ENABLE_OTLP_EXPORTER` | `false` | |
| Application Insights Connection String | `APPLICATIONINSIGHTS_CONNECTION_STRING` | _(empty)_ | ✅ |
| Mode | `--mode` | `namespace` | |
| Read Only | `--read-only` | `false` | |
| Debug | `--debug` | `false` | |

The bundle always passes these values to the server process, so they take precedence over environment variables set elsewhere. For example, to opt out of telemetry for a bundle install, turn off **Collect Telemetry** rather than exporting `AZURE_MCP_COLLECT_TELEMETRY=false` (see [Telemetry Configuration](#telemetry-configuration)).

</details>

<!-- remove-section: end remove_package_manager_section -->
<!-- remove-section: end remove_entire_installation_sub_section -->

# Remote Setup

Host the Azure MCP Server as a remote endpoint when your client requires HTTP-based MCP servers (for example, Microsoft Foundry and Microsoft Copilot Studio) or when you want to share a single deployment across users and environments. The server can be self-hosted on [Azure Container Apps](https://learn.microsoft.com/azure/container-apps/overview).

See the remote hosting [azd templates](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/azd-templates/README.md) for deployment options.

# Usage

## Getting Started

1. Open GitHub Copilot in [VS Code](https://code.visualstudio.com/docs/copilot/chat/chat-agent-mode) <!-- remove-section: start vsix remove_intellij_uri -->or [IntelliJ](https://github.blog/changelog/2025-05-19-agent-mode-and-mcp-support-for-copilot-in-jetbrains-eclipse-and-xcode-now-in-public-preview/#agent-mode)<!-- remove-section: end remove_intellij_uri --> and switch to Agent mode.
1. Click `refresh` on the tools list
    - You should see the Azure MCP Server in the list of tools
1. Try a prompt that tells the agent to use the Azure MCP Server, such as `List my Azure Storage containers`
    - The agent should be able to use the Azure MCP Server tools to complete your query
1. Check out the [documentation](https://learn.microsoft.com/azure/developer/azure-mcp-server/) and review the [troubleshooting guide](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/TROUBLESHOOTING.md) for commonly asked questions
1. We're building this in the open. Your feedback is much appreciated, and will help us shape the future of the Azure MCP server
    - 👉 [Open an issue in the public repository](https://github.com/microsoft/mcp/issues/new/choose)

## Sovereign Cloud Support

Azure MCP Server supports connecting to Azure sovereign clouds. By default, it authenticates against the Azure Public Cloud.

| Cloud | Aliases |
|-------|---------|
| Azure Public Cloud | `AzureCloud`, `AzurePublicCloud`, `Public`, `AzurePublic` |
| Azure China Cloud | `AzureChinaCloud`, `China`, `AzureChina` |
| Azure US Government | `AzureUSGovernment`, `USGov`, `AzureUSGovernmentCloud`, `USGovernment` |

*_The aliases are case insensitive._

Use the `--cloud` option when starting the server, or set the `AZURE_CLOUD` environment variable:

```bash
# Command line
azmcp server start --cloud AzureChinaCloud

# Environment variable (PowerShell)
$env:AZURE_CLOUD = "AzureUSGovernment"
azmcp server start
```

Before connecting, authenticate your local tools against the target cloud:

```bash
# Azure CLI
az cloud set --name AzureChinaCloud
az login

# Azure PowerShell
Connect-AzAccount -Environment AzureChinaCloud
```

For full configuration options, see the [Sovereign Clouds documentation](https://github.com/microsoft/mcp/blob/main/docs/sovereign-clouds.md).

## What can you do with the Azure MCP Server?

✨ The Azure MCP Server supercharges your agents with Azure context. Here are some cool prompts you can try:

### 🧮 Microsoft Foundry

* List Microsoft Foundry models
* Deploy Microsoft Foundry models
* List Microsoft Foundry model deployments
* List knowledge indexes
* Get knowledge index schema configuration
* Create Microsoft Foundry agents
* List Microsoft Foundry agents
* Connect and query Microsoft Foundry agents
* Evaluate Microsoft Foundry agents

### 📊 Azure Advisor

Recommendation list and summary use `subscriptions`, `recommendation-type-ids`, and
`resource-types` arrays, including one-element arrays for single selections. Prevalidation
also uses `subscriptions` but retains one required `recommendation-type-id`. Single-target
get operations and recommendation-update inputs are unchanged.

* "List my Advisor recommendations"
* "Show the next page of my Advisor recommendations using the returned continuation token"
* "List Advisor recommendations for service group 'my-service-group'"
* "Show the prioritized Advisor recommendations for service group 'my-service-group'"
* "What should I fix first? Show my top 10 Advisor recommendations"
* "Summarize the key themes from my Advisor recommendations"
* "Summarize the key themes from Advisor recommendations in service group 'my-service-group'"
* "Show the top 10 most common Advisor recommendation types"
* "Prevalidate the selected idle resources for locks, dependencies, and recent activity without deleting or changing anything"
* "Break down Advisor recommendations in service group 'my-service-group' by impact"
* "Break down my Advisor recommendations by lifecycle status"
* "Summarize active service-retirement recommendations by retirement date"
* "Mark an Advisor recommendation as completed"
* "Mark an Advisor recommendation as completed in service group 'my-service-group'"
* "Dismiss an Advisor recommendation because the risk is acceptable"
* "Postpone an Advisor recommendation in service group 'my-service-group' until \<future-date-time-with-offset>"
* "Postpone an Advisor recommendation until December 31, 2026"
* "Postpone these selected Advisor recommendation IDs together in my service group until \<future-date-time-with-offset>, with one batch approval"
* "Before I deploy virtual machines, list the Advisor recommendation metadata that could apply to them"
* "Show Advisor service retirements on or after March 31, 2026"
* "Show Advisor insights for service group 'my-service-group'"
* "Show Advisor insights for my subscription"
* "Give me Advisor insights across all my service groups and subscriptions"
* "How much retirement exposure has my subscription reduced or increased since its Day 1 count?"
* "What is the status of service group 'my-service-group'?"
* "Which mission-critical service groups need attention?"
* "Get Advisor metadata for a recommendation type id"
* "How do I fix an Advisor recommendation type id? Get the ARM, Bicep, CLI, PowerShell and terraform artifacts to remediate it"

### 🎤 Azure AI Services Speech

* "Convert this audio file to text using Azure Speech Services"
* "Recognize speech from my audio file with language detection"
* "Transcribe speech from audio with profanity filtering"
* "Transcribe audio with phrase hints for better accuracy"
* "Convert text to speech and save to output.wav"
* "Synthesize speech from 'Hello, welcome to Azure' with Spanish voice"
* "Generate MP3 audio from text with high quality format"

### ⚙️ Azure App Configuration

* "List my App Configuration stores"
* "Show my key-value pairs in App Config"

### ⚙️ Azure App Lens

* "Help me diagnose issues with my app"

### 🕸️ Azure App Service

* "Add a database connection for an App Service web app"
* "List the web apps in my subscription"
* "Show me the web apps in my 'my-resource-group' resource group"
* "Get the details for web app 'my-webapp' in 'my-resource-group'"
* "Get the application settings for my web app 'my-webapp' in 'my-resource-group'"
* "Add application setting 'LogLevel' with value 'INFO' to my 'my-webapp' in 'my-resource-group'"
* "Set application setting 'LogLevel' to 'WARNING' to my 'my-webapp' in 'my-resource-group'"
* "Delete application setting 'LogLevel' from my 'my-webapp' in 'my-resource-group'"
* "List the deployments for web app 'my-webapp' in 'my-resource-group'"
* "Get the deployment 'deployment-id' for web app 'my-webapp' in 'my-resource-group'"
* "List the diagnostic detectors for web app 'my-webapp' in 'my-resource-group'"
* "Diagnose the web app 'my-webapp' with detector 'detector-name' in 'my-resource-group'"
* "Start the web app 'my-webapp' in 'my-resource-group'"
* "Stop the web app 'my-webapp' in 'my-resource-group'"
* "Restart the web app 'my-webapp' in 'my-resource-group'"
* "Soft restart the web app 'my-webapp' in 'my-resource-group' waiting for restart to complete"

### 🛡️ Azure Backup

Read asynchronous operation status with `azurebackup_operation_get` (Recovery Services vaults only).
Query vault scope, or supply both container and protected item for item scope. Operation IDs are not
job IDs: only actual job IDs returned by Azure can be used with `azurebackup_job_get`; no job is valid.

* "Get asynchronous operation 'operation-id' in RSV vault 'myvault', resource group 'myRG', subscription 'mySubscription'"
* "Check operation 'operation-id' for protected item 'item' in container 'container' of RSV vault 'myvault', resource group 'myRG', subscription 'mySubscription'"

Vault creation checks whether the requested Recovery Services vault or Backup vault already exists and rejects existing vaults. Use `azurebackup_vault_update` to modify an existing vault. Creation requires read permission on the target vault in addition to write permission. The existence check and creation are separate ARM requests, so this check is not an atomic guarantee against concurrent creation by another caller.

* "Create a Recovery Services vault named 'myvault' in resource group 'myRG' in eastus with vault-type 'rsv'"
* "Get details of backup vault 'myvault' in resource group 'myRG'"
* "Create a backup policy for Azure VMs in vault 'myvault'"
* "Update backup policy schedule time to 04:00 in vault 'myvault'"
* "Update existing Enhanced Hourly VM policy 'myEnhancedPolicy' in Recovery Services vault 'myvault', resource group 'myRG', subscription 'my-subscription': set time zone to 'India Standard Time' and hourly window start to 08:00 local (converted to 02:30 UTC), preserving the interval and duration"
* "List protectable items in my backup vault"
* "Check backup status for my Azure resource in eastus"
* "Get recovery points for a protected item"
* "Find unprotected resources in my subscription"
* "Configure soft delete to 'AlwaysOn' and immutability to 'Locked' on my vault"
* "Enable cross-region restore on my vault"
* "Restore a soft-deleted backup item in vault 'myvault' for datasource '/subscriptions/.../virtualMachines/myvm'"

### 🖥️ Azure CLI Generate

* Generate Azure CLI commands based on user intent

Example prompts that generate Azure CLI commands:

* "Get the details for app service plan 'my-app-service-plan'"

### 🖥️ Azure CLI Install

* Get installation instructions for Azure CLI, Azure Developer CLI and Azure Functions Core Tools CLI for your platform.

### 📞 Azure Communication Services

* "Send an SMS message to +1234567890"
* "Send SMS with delivery reporting enabled"
* "Send a broadcast SMS to multiple recipients"
* "Send SMS with custom tracking tag"
* "Send an email from 'sender@example.com' to 'recipient@example.com' with subject 'Hello' and message 'Welcome!'"
* "Send an HTML email to multiple recipients with CC and BCC using Azure Communication Services"
* "Send an email with reply-to address 'reply@example.com' and subject 'Support Request'"
* "Send an email from my communication service endpoint with custom sender name and multiple recipients"
* "Send an email to 'user1@example.com' and 'user2@example.com' with subject 'Team Update' and message 'Please review the attached document.'"

### 🖥️ Azure Compute

* "List all my managed disks in subscription 'my-subscription'"
* "Show me all disks in resource group 'my-resource-group'"
* "Get details of disk 'my-disk' in resource group 'my-resource-group'"
* "Create a 128 GB Premium_LRS managed disk named 'my-disk' in resource group 'my-resource-group'"
* "Create a managed disk from snapshot in resource group 'my-resource-group'"
* "Create a disk 'my-disk' in resource group 'my-resource-group' with tags env=prod team=infra"
* "Delete managed disk 'my-disk' in resource group 'my-resource-group'"
* "Update disk 'my-disk' in resource group 'my-resource-group' to 256 GB"
* "Change the SKU of disk 'my-disk' to Premium_LRS"
* "Set the IOPS limit on ultra disk 'my-disk' in resource group 'my-resource-group' to 10000"
* "List all virtual machines in my subscription"
* "Show me all VMs in resource group 'my-resource-group'"
* "Get details for virtual machine 'my-vm' in resource group 'my-resource-group'"
* "Get virtual machine 'my-vm' with instance view including power state and runtime status"
* "Show me the power state and provisioning status of VM 'my-vm'"
* "What is the current status of my virtual machine 'my-vm'?"
* "Create a new VM named 'my-vm' in resource group 'my-rg' for web workloads"
* "Create a Linux VM with Ubuntu 22.04 and SSH key authentication"
* "Create a development VM with Standard_B2s size in East US"
* "Update VM 'my-vm' tags to environment=production"
* "Create a VMSS named 'my-vmss' with 3 instances for web workloads"
* "Update VMSS 'my-vmss' capacity to 5 instances"
* "Delete virtual machine 'my-vm' in resource group 'my-resource-group'"
* "Force delete VM 'my-vm' in resource group 'my-rg' using force-deletion"
* "Start VM 'my-vm' in resource group 'my-rg'"
* "Stop VM 'my-vm' in resource group 'my-rg'"
* "Deallocate VM 'my-vm' in resource group 'my-rg' to stop billing"
* "Restart VM 'my-vm' in resource group 'my-rg'"
* "Delete virtual machine scale set 'my-vmss' in resource group 'my-resource-group'"
* "Force delete VMSS 'my-vmss' in resource group 'my-rg' using force-deletion"

### �📦 Azure Container Apps

* "List the container apps in my subscription"
* "Show me the container apps in my 'my-resource-group' resource group"

### 🔐 Azure Confidential Ledger

* "Append entry {"foo":"bar"} to ledger contoso"
* "Get entry with id 2.40 from ledger contoso"

### 📦 Azure Container Registry (ACR)

* "List all my Azure Container Registries"
* "Show me my container registries in the 'my-resource-group' resource group"
* "List all my Azure Container Registry repositories"

### 📊 Azure Cosmos DB

* "Show me all my Cosmos DB databases"
* "List containers in my Cosmos DB database"
* "Infer the schema of container 'items' in database 'mydb' for Cosmos DB account 'myaccount'"
* "Show me the 15 most recent documents in container 'items' of database 'mydb' in Cosmos DB account 'myaccount'"
* "Get the document with id '123' from container 'items' in database 'mydb' of Cosmos DB account 'myaccount'"
* "Search documents in container 'items' from database 'mydb' where 'description' contains 'wireless headphones'"
* "Find documents similar to 'noise cancelling earbuds' in container 'items' of database 'mydb' using vector property 'embedding'"

### Azure Data Manager for Energy

* "Check authentication and connectivity for my ADME endpoint and data partition"
* "Check health for my customer-hosted ADME endpoint using its resource application ID as the token audience"
* "Get an ADME schema by kind"
* "List shared Well schemas from my ADME data partition"
* "Find ADME records matching an indexed-field Lucene query across multiple or wildcard kinds"
* "Aggregate ADME search results by kind and sort them by id"
* "Start a point-in-time ADME search snapshot to process more than 10,000 records"
* "Continue an ADME snapshot search from its cursor"
* "Continue an ADME search or record listing using the previous response's nextCursor"
* "Fetch multiple OSDU records by id from my ADME data partition"
* "Get an OSDU record by id or version from my ADME data partition"
* "List OSDU record ids for a kind in my ADME data partition"
* "List all versions of an OSDU record in my ADME data partition"

ADME search and record listings return `nextCursor` for continuation. Pass it unchanged as `--cursor` with the original
target and query parameters. Record listings allow you to change `--limit` between pages.

For customer-hosted ADME instances, pass the resource application ID or App ID URI with `--auth-app-id`. The server requests the corresponding `/.default` scope; when this option is omitted, it uses the standard Azure Energy resource audience.

### 🧮 Azure Data Explorer

* "Get Azure Data Explorer databases in cluster 'mycluster'"
* "Sample 10 rows from table 'StormEvents' in Azure Data Explorer database 'db1'"

### 🐘 Azure Database for PostgreSQL

* "List all PostgreSQL servers in my subscription"
* "Show me the tables in the PostgreSQL database 'mydb' in server 'myserver' as user 'myuser'"
* "Show me the schema of table 'users' in the PostgreSQL database 'mydb' in server 'myserver' as user 'myuser'"
* "Show me all items that contain the word 'error' in the PostgreSQL database 'mydb' in server 'myserver' as user 'myuser'"
* "Show me the configuration of PostgreSQL server 'myserver' in resource group 'my-resource-group' as user 'myuser'"

### 🔧 Azure Device Provisioning Service

* "Show me Device Provisioning Service 'my-dps' in resource group 'my-resource-group' of my subscription 'my-subscription'"
* "Get the ID scope, allocation policy, endpoints, and linked IoT Hubs for DPS instance 'my-dps'"
* "Show the configuration of DPS instance 'my-dps' without returning connection strings or keys"
* "Show the current provisioning status of these 10 registration IDs in DPS 'my-dps'"
* "Which devices in this DPS test cohort are assigned, still assigning, failed, or missing?"
* "Verify whether this device cohort was assigned to the expected IoT Hub"
* "Diagnose why device 'device-001' failed to provision through DPS 'my-dps'"
* "Explain the DPS error code and recommended next actions for registration 'device-001'"
* "Check whether device 'device-001' was assigned to the expected IoT Hub"
* "Diagnose device 'device-001' as a reconnect journey without recommending unnecessary reprovisioning"
* "Assess whether enrollment group 'factory-a' is configuration-compatible while diagnosing device 'device-001'"
* "Create a redacted escalation package for the failed DPS registration 'device-001'"

### 📣 Azure Event Grid

* "List all Event Grid topics in subscription 'my-subscription'"
* "Show me the Event Grid topics in my subscription"
* "List all Event Grid topics in resource group 'my-resourcegroup' in my subscription"
* "List Event Grid subscriptions for topic 'my-topic' in resource group 'my-resourcegroup'"
* "List Event Grid subscriptions for topic 'my-topic' in subscription 'my-subscription'"
* "List Event Grid Subscriptions in subscription 'my-subscription'"
* "List Event Grid subscriptions for topic 'my-topic' in location 'my-location'"
* "Publish an event with data '{\"name\": \"test\"}' to topic 'my-topic' using CloudEvents schema"
* "Send custom event data to Event Grid topic 'analytics-events' with EventGrid schema"

### ⚡ Azure Event Hubs

* "Get details for Event Hubs namespace 'my-namespace' in resource group 'my-rg'"
* "Update tags on Event Hubs namespace 'my-namespace' in resource group 'my-rg'"
* "Get details for Event Hub 'my-eventhub' in namespace 'my-namespace' of resource group 'my-rg'"
* "Get consumer group 'my-consumergroup' for Event Hub 'my-eventhub' in namespace 'my-namespace' of resource group 'my-rg'"
* "Delete consumer group 'my-consumergroup' from Event Hub 'my-eventhub' in namespace 'my-namespace' and resource group 'my-rg'"

### 📂 Azure File Shares

* "Get details about a specific file share in my resource group"
* "Create a new Azure managed file share with NFS protocol"
* "Create a file share with 64 GiB storage, 3000 IOPS, and 125 MiB/s throughput"
* "Update the provisioned storage size of my file share"
* "Update network access settings for my file share"
* "Delete a file share from my resource group"
* "Check if a file share name is available"
* "Get details about a file share snapshot"
* "Create a snapshot of my file share"
* "Update tags on a file share snapshot"
* "Delete a file share snapshot"
* "Get a private endpoint connection for my file share"
* "Update private endpoint connection status to Approved"
* "Delete a private endpoint connection"
* "Get file share limits and quotas for a region"
* "Get provisioning recommendations for my file share workload"
* "Get usage data and metrics for my file share"

### 🔎 Foundry IQ (Azure AI Search)

* "What indexes do I have in my Azure AI Search service 'mysvc'?"
* "Let's search this index for 'my search query'"

### 💡 Azure Insights

* "Generate insights from my current subscription"
* "Summarize what's deployed across my Azure environment and highlight notable patterns"
* "Analyze my tenant and give me insights about the overall infrastructure"
* "What can you tell me about my existing Azure environment?"
* "Analyze subscription <subscription_id> for architectural patterns"
* "Analyze my Azure infrastructure and surface patterns to help me plan my next project"
* "Generate insights about my Azure environment to help me plan a new data analytics platform"
* "What insights can you derive about my subscription to help me plan a containerized microservices workload on AKS?"

### 🌐 Azure IoT Hub

* "Show me IoT Hub 'my-iot-hub' in resource group 'my-resource-group' of my subscription 'my-subscription'"
* "Get details for IoT Hub 'my-iot-hub' in resource group 'my-resource-group' of my subscription 'my-subscription'"
* "List devices in IoT Hub 'my-iot-hub' in resource group 'my-resource-group'"
* "Show device 'my-device' in IoT Hub 'my-iot-hub' in resource group 'my-resource-group'"
* "Show device statistics for IoT Hub 'my-iot-hub' in resource group 'my-resource-group'"
* "Get the device twin for 'my-device' in IoT Hub 'my-iot-hub'"
* "Query all devices in IoT Hub 'my-iot-hub' in resource group 'my-resource-group'"
* "Compile an IoT Hub query for devices where reported batteryLevel is less than 20"
* "Discover the queryable device twin fields in IoT Hub 'my-iot-hub'"
* "Show routing endpoint health for IoT Hub 'my-iot-hub' in resource group 'my-resource-group'"
* "Show routing endpoint diagnostics for IoT Hub 'my-iot-hub' in resource group 'my-resource-group'"

### 🏭 Azure IoT Operations

* "List all Azure IoT Operations instances in my subscription"
* "Get details for Azure IoT Operations instance 'my-instance' in resource group 'my-resource-group'"

The instance list response always includes `areResultsTruncated`, indicating whether results were truncated.

### 🔑 Azure Key Vault

* "List all secrets in my key vault 'my-vault'"
* "Create a new secret called 'apiKey' with value 'xyz' in key vault 'my-vault'"
* "List all keys in key vault 'my-vault'"
* "Create a new RSA key called 'encryption-key' in key vault 'my-vault'"
* "List all certificates in key vault 'my-vault'"
* "Import a certificate file into key vault 'my-vault' using the name 'tls-cert'"
* "Get the account settings for my key vault 'my-vault'"

### ☸️ Azure Kubernetes Service (AKS)

* "List my AKS clusters in my subscription"
* "Show me all my Azure Kubernetes Service clusters"
* "List the node pools for my AKS cluster"
* "Get details for the node pool 'np1' of my AKS cluster 'my-aks-cluster' in the 'my-resource-group' resource group"

### 🚀 Azure Managed Grafana

* "List all Managed Grafana workspaces in my subscription"
* "Find Azure Managed Grafana workspaces available in subscription 'my-subscription'"

### ⚡ Azure Managed Lustre

* "List the Azure Managed Lustre clusters in resource group 'my-resource-group'"
* "How many IP addresses do I need to create a 128 TiB cluster of AMLFS 500?"
* "Check if 'my-subnet-id' can host an Azure Managed Lustre with 'my-size' TiB and 'my-sku' in 'my-region'"
* "Create a 4 TiB Azure Managed Lustre filesystem in 'my-region' attaching to 'my-subnet' in virtual network 'my-virtual-network'"
* "Create an expansion job to increase the storage capacity of my AMLFS filesystem 'my-filesystem' to 128 TiB in resource group 'my-rg'"
* "Get the expansion job 'my-expansion-job' for AMLFS filesystem 'my-filesystem' in resource group 'my-rg'"
* "List all expansion jobs for the AMLFS filesystem 'my-filesystem' in resource group 'my-rg'"
* "Delete the expansion job 'my-expansion-job' for AMLFS filesystem 'my-filesystem' in resource group 'my-rg'"

### Azure Marketplace

Marketplace product listings return one page at a time. To get the next page, pass `nextCursor` unchanged as `--cursor`
with the same subscription, tenant, and listing options. Stop when `nextCursor` is absent.

### 📊 Azure Monitor

* "Query an Analytics table in my Log Analytics workspace"
* "Search a Basic or Auxiliary table in my Log Analytics workspace over the last day"
* "Validate this log data against the schema of data collection rule 'my-dcr' in resource group 'my-rg' before uploading it"
* "Upload these log records to Azure Monitor using data collection endpoint 'my-endpoint', data collection rule 'my-dcr-immutable-id', and stream 'Custom-MyTable_CL'"
* "List my Azure Monitor Health Models"
* "Get details for my Azure Monitor Health Model 'my-health-model'"
* "Why is my Azure Monitor Health Model 'my-health-model' degraded? Trace it to the signals that drive it"
* "List the distributed trace accounts in my subscription"
* "Show me the trace and span schema fields for Azure Monitor Workspace 'my-trace-workspace' in resource group 'my-rg'"
* "Query the last 30 minutes of distributed traces in 'my-trace-workspace' in resource group 'my-rg' where duration exceeds 100ms"
* "Find attributes distinguishing traces with span_count > 10 from other traces in Trace Store workspace 'my-trace-workspace' in resource group 'my-rg', using the last 30 minutes for both windows"
* "Analyze the critical path for trace ID '<trace-id>' in Trace Store workspace 'my-trace-workspace' in resource group 'my-rg' from '<start-time>' to '<end-time>'"
* "Resume polling trace query operation '<operation-id>' for workspace 'my-trace-workspace' in resource group 'my-rg'"
* "Cancel the running distributed trace query with operation id '<operation-id>' for workspace 'my-trace-workspace' in resource group 'my-rg'"

_Distributed trace commands require an Azure Monitor Workspace onboarded to Trace Store, which is in private preview._

### 🧭 Azure Monitor Instrumentation (under Azure Monitor)

* "List available Azure Monitor onboarding learning resources"
* "Get the learning resource at 'concepts/dotnet/opentelemetry-pipeline.md'"
* "Start Azure Monitor instrumentation orchestration for my local workspace"
* "Continue to the next orchestration step after I complete the previous action"
* "Send brownfield analysis findings to continue migration planning"

### Azure Monitor dashboards with Grafana

* Find, inspect, and update saved Azure Monitor dashboards with Grafana
* Query Azure Monitor logs, metrics, Application Insights traces, activity logs, and resource health
* Run PromQL queries against Azure Monitor managed service for Prometheus workspaces
* Run KQL queries against Azure Data Explorer (Kusto) clusters
* Inspect Azure Monitor health models and their history

_These tools come from the [Azure Monitor dashboards with Grafana remote MCP server](https://learn.microsoft.com/azure/managed-grafana/azure-monitor-dashboards-mcp-server), which accepts Microsoft Entra ID user accounts only. They are unavailable when Azure MCP authenticates as a service principal or managed identity._

### 💾 Azure NetApp Files

* "List my Azure NetApp Files accounts"
* "Get details about my NetApp account 'mynetappaccount'"
* "Create a new NetApp account in East US"
* "Update tags on my NetApp account 'mynetappaccount'"
* "Create a 4 TiB Premium capacity pool named 'my-pool' in Azure NetApp Files account 'my-account' in resource group 'my-resource-group'"
* "Show the configuration and provisioning state of capacity pool 'my-pool' in Azure NetApp Files account 'my-account'"
* "Resize capacity pool 'my-pool' in Azure NetApp Files account 'my-account' to 8 TiB"

### 📊 Azure Quota

* "Check resource usage and quota for 'Microsoft.App/containerApps' in region 'eastus'"
* "Check current quota and usage for 'Microsoft.Compute/virtualMachines,Microsoft.Storage/storageAccounts' in 'westeurope'"
* "List available regions for resource type 'Microsoft.Web/sites'"
* "Find available regions for cognitive service model 'gpt-4o' of type 'Microsoft.CognitiveServices/accounts'"

### 🔧 Azure Resource Management

* "List my resource groups"
* "List my Azure CDN endpoints"
* "Help me build an Azure application using Node.js"

### 🩺 Azure Resource Health

* "Get availability status for resource '/subscriptions/my-sub/resourceGroups/my-rg/providers/Microsoft.Compute/virtualMachines/my-vm'"
* "Check current health and availability of my Azure resource 'my-vm'"
* "List active service health issues in my subscription"
* "List planned maintenance events affecting my Azure resources"
* "Find service health event details for tracking ID 'ABC1-XYZ'"

### 💲 Azure Retail Pricing

* "Get retail pricing for SKU 'Standard_D2s_v5' in region 'eastus'"
* "Check pricing for Virtual Machines SKU 'Standard_E4s_v5' in region 'westeurope' with currency 'EUR'"
* "Get one-year and three-year reservation pricing for SKU 'Standard_B2s'"
* "Find retail prices for Azure App Service in region 'centralus'"

### 🗄️ Azure SQL Database

* "List all SQL servers in my subscription"
* "List all SQL servers in my resource group 'my-resource-group'"
* "Show me details about my Azure SQL database 'mydb'"
* "List all databases in my Azure SQL server 'myserver'"
* "Update the performance tier of my Azure SQL database 'mydb'"
* "Rename my Azure SQL database 'mydb' to 'newname'"
* "List all firewall rules for my Azure SQL server 'myserver'"
* "Create a firewall rule for my Azure SQL server 'myserver'"
* "Delete a firewall rule from my Azure SQL server 'myserver'"
* "List all elastic pools in my Azure SQL server 'myserver'"
* "List Active Directory administrators for my Azure SQL server 'myserver'"
* "Create a new Azure SQL server in my resource group 'my-resource-group'"
* "Show me details about my Azure SQL server 'myserver'"
* "Delete my Azure SQL server 'myserver'"

### 📶 Azure SignalR Service

* "List all SignalR services in my subscription"
* "List SignalR services in resource group 'my-resource-group'"
* "Get details for SignalR service 'my-signalr' in resource group 'my-resource-group'"

### 🤖 Azure SRE Agent

* "List my Azure SRE Agent resources"
* "Show me the SRE sub-agent named 'incident-bot' on agent 'sre-prod'"
* "Create a new SRE sub-agent named 'incident-bot' with these instructions on agent 'sre-prod'"
* "List the connectors registered on SRE Agent 'sre-prod'"
* "Register a Kusto connector on SRE Agent 'sre-prod' pointing at cluster 'https://help.kusto.windows.net'"
* "Register an MCP connector on SRE Agent 'sre-prod' for the Azure MCP server"
* "List the safety hooks configured on SRE Agent 'sre-prod'"
* "Activate the 'pre-prod-approval' hook for thread 'thread-123' on SRE Agent 'sre-prod'"
* "Create a new investigation thread on SRE Agent 'sre-prod' and ask it to look into elevated 5xx in payments-api"
* "Send a follow-up message to thread 'thread-123' on SRE Agent 'sre-prod'"
* "Run an autonomous investigation on SRE Agent 'sre-prod' with up to 20 iterations"
* "List scheduled tasks on SRE Agent 'sre-prod'"
* "Create a scheduled task on SRE Agent 'sre-prod' that runs every 15 minutes"
* "List active incidents on SRE Agent 'sre-prod'"
* "Declare an incident on SRE Agent 'sre-prod' for elevated error rates"
* "Generate a remediation workflow on SRE Agent 'sre-prod' from the latest investigation"
* "Search SRE Agent 'sre-prod' memories for prior occurrences of this alert"
* "Produce a remediation plan on SRE Agent 'sre-prod' for incident 'inc-42'"

### 💾 Azure Storage

* "List my Azure storage accounts"
* "Get details about my storage account 'mystorageaccount'"
* "Create a new storage account in East US with Data Lake support"
* "Get details about my Storage container"
* "Diagnose disk performance and throttling for my Azure virtual machine"
* "Browse the top-level blobs and virtual folders in my blob container, returning at most 100 results"
* "Show the blobs and subfolders directly under datasets/ in my blob container"
* "Upload my file to the blob container"

Blob, container, and table listings return one page of up to 100 items. To continue, pass `nextCursor` unchanged as
`--cursor` with the same account and tenant, plus the same container, prefix, and delimiter where applicable.
An empty page can still include `nextCursor`; continue until it is absent.

### 🔄 Azure Migrate

* "Generate a Platform Landing Zone"
* "Turn off DDoS protection in my Platform Landing Zone"
* "Turn off Bastion host in my Platform Landing Zone"

### 🛡️ Azure Resilience Management

Goals support the GA `2026-10-01` API with nested zonal resiliency settings, not
goal templates or flat HA/DR payloads. Commands are service-group-scoped and do
not take a subscription option. Assignment names use 3-24 ASCII letters, digits,
or hyphens. Assignment PATCH only replaces or clears SLI
associations; it cannot change the zonal requirement. See the
[Goals command reference](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/azmcp-commands.md#goals-ga-api-contract)
for payloads and completion semantics. The tools use the released
`Azure.ResourceManager.ResilienceManagement` SDK `1.0.0`.

* "List all resilience goal assignments in service group 'my-service-group'"
* "List the resources of goal assignment 'my-assignment' in service group 'my-service-group'"
* "Create goal assignment 'my-assignment' in service group 'my-service-group' requiring zonal resiliency"
* "Replace the service-level indicator associations of goal assignment 'my-assignment' in service group 'my-service-group' with existing Microsoft.Monitor/slis resources from that same service group, preserving its zonal requirement"
* "Clear the service-level indicator associations of goal assignment 'my-assignment' in service group 'my-service-group', without deleting the indicators or changing its zonal requirement"
* "Delete goal assignment 'my-assignment' from service group 'my-service-group' without deleting the underlying Azure resources"
* "Recommend zonal capacity for non-resilient resources of goal assignment 'my-assignment' in service group 'my-service-group'"
* "Refresh tracked resources of goal assignment 'my-assignment' in service group 'my-service-group' after membership changes"
* "Exclude a selected resource from zonal participation in goal assignment 'my-assignment' in service group 'my-service-group'"
* "List my resilience usage plans in resource group 'my-rg'"
* "List the enrollments of usage plan 'my-plan' in resource group 'my-rg'"
* "List all resilience recovery plans in service group 'my-service-group'"
* "Get the recovery plan 'my-recovery-plan' in service group 'my-service-group'"
* "Create a Zonal recovery plan 'my-recovery-plan' in service group 'my-service-group' with a system-assigned identity"
* "Update recovery plan 'my-recovery-plan' in service group 'my-service-group' to use user-assigned identity '/subscriptions/my-subscription/resourceGroups/my-rg/providers/Microsoft.ManagedIdentity/userAssignedIdentities/my-identity'"
* "Include recovery resource 'my-resource' in recovery plan 'my-recovery-plan' in service group 'my-service-group' and configure its protection settings"
* "Exclude recovery resource 'my-resource' from recovery plan 'my-recovery-plan' in service group 'my-service-group'"
* "Remove recovery resource 'my-resource' from recovery plan 'my-recovery-plan' in service group 'my-service-group'"
* "Delete recovery plan 'my-recovery-plan' from service group 'my-service-group' and report whether it existed"
* "List the recovery jobs of recovery plan 'my-recovery-plan' in service group 'my-service-group'"
* "Check whether recovery plan 'my-recovery-plan' and its protected resources are ready for recovery operations in service group 'my-service-group'"
* "Validate which resources in recovery plan 'my-recovery-plan' in service group 'my-service-group' can fail over from 'eastus'"
* "Fail over recovery plan 'my-recovery-plan' in service group 'my-service-group' from source location 'eastus'"
* "Reprotect resources for recovery plan 'my-recovery-plan' in service group 'my-service-group'"
* "Finalize recovery plan 'my-recovery-plan' in service group 'my-service-group'"
* "Resume paused recovery job 'my-job' for recovery plan 'my-recovery-plan' in service group 'my-service-group'"
* "Retry failed recovery job 'my-job' for recovery plan 'my-recovery-plan' in service group 'my-service-group'"
* "List all runs of drill 'my-drill' in service group 'my-service-group'"
* "Get drill run 'my-drill-run' for drill 'my-drill' in service group 'my-service-group'"
* "List all resources of drill run 'my-drill-run' for drill 'my-drill' in service group 'my-service-group'"
* "Get resource 'my-resource' from drill run 'my-drill-run' for drill 'my-drill' in service group 'my-service-group'"
* "Update resilience drill 'my-drill' in service group 'my-service-group' to use manual RBAC setup"
* "Create a zonal resilience drill 'my-drill' in service group 'my-service-group'"
* "Get the resilience drill 'my-drill' in service group 'my-service-group'"
* "List all resilience drills in service group 'my-service-group'"
* "List all resources targeted by drill 'my-drill' in service group 'my-service-group'"
* "Get drill resource 'my-resource' for drill 'my-drill' in service group 'my-service-group'"
* "Start resilience drill 'my-drill' in service group 'my-service-group' in Failover mode"
* "Run a TestFailover for resilience drill 'my-drill' in service group 'my-service-group'"
* "End resilience drill 'my-drill' in service group 'my-service-group' and attest it as Success with notes 'Validation completed'"
* "Stop the running resilience drill 'my-drill' in service group 'my-service-group' and attest it as Failed"
* "Add the note 'Failover validation completed' to drill run 'my-drill-run' for drill 'my-drill' in service group 'my-service-group'"
* "Start failover for drill run 'my-drill-run' of drill 'my-drill' in service group 'my-service-group', using source location 'eastus-az1'"
* "Resume paused drill run 'my-drill-run' for drill 'my-drill' in service group 'my-service-group' and proceed from fault injection to failover"
* "Reprotect failed-over resources in drill run 'my-drill-run' for drill 'my-drill' in service group 'my-service-group'"
* "Generate the report for drill run 'my-drill-run' of drill 'my-drill' in service group 'my-service-group'"
* "Get a download link for the report of drill run 'my-drill-run' of drill 'my-drill' in service group 'my-service-group'"
* "Create a Basic resilience usage plan 'my-plan' in resource group 'my-rg'"
* "Enroll service group 'my-service-group' into usage plan 'my-plan' in resource group 'my-rg'"

### 🧭 Azure Resiliency Agent

Use the Azure Resiliency Agent for conversational, backend-authoritative resiliency workflows that
may require interpretation, clarification, prerequisite orchestration, confirmation, or generated
artifacts. Use the atomic Azure Resilience Management and Azure Backup commands when the requested
operation is already fully specified and maps directly to one command.

* "Show the zonal-resiliency posture of Service Group 'my-service-group'"
* "Check the zonal-resiliency prerequisites and blockers for existing resource '<resource-id>' without changing Azure"
* "Make existing App Service plan '<resource-id>' zone-redundant only after explicit confirmation"
* "Generate a PowerShell remediation script for existing non-zonal resource '<resource-id>' without running it"
* "List my saved Azure application discoveries and show the selected application-resource boundary report"
* "Create a proposed Service Group arrangement from my latest discovery, then execute the persisted arrangement only after confirmation"
* "Assess Azure Backup protected-versus-unprotected coverage for Service Group 'my-service-group'"
* "Assess and safely enable Azure VM Backup for '<resource-id>', including compatible vault, policy, and disk choices"
* "Generate native PowerShell automation to configure Azure VM Backup for '<resource-id>' without executing it"
* "Compare drill outcomes across my visible Service Groups and explain their readiness blockers"
* "Compare Recovery Plans and guide me through the missing prerequisites for a confirmed plan configuration"

### Azure Resource Manager

* Use Azure resource graph to query Azure resources
* Create, view and cancel ARM template deployments

### Azure Terraform

* "Get the documentation for azurerm_virtual_network"
* "Show me the arguments for azurerm_storage_account"
* "Get AzAPI documentation for Microsoft.Storage/storageAccounts"
* "Get AzAPI docs for Microsoft.Compute/virtualMachines with API version 2024-07-01"
* "List all available Azure Verified Modules"
* "Show all versions of avm-res-network-virtualnetwork"
* "Get the documentation for avm-res-storage-storageaccount version 0.1.0"
* "Get the documentation for the avm-ptn-aiml-ai-foundry pattern module"
* "Export all resources in resource group my-rg to Terraform"
* "Export all storage accounts in my subscription using a resource graph query"
* "Validate Terraform files in ./my-terraform-folder against Azure security policies"
* "Validate my Terraform plan file against Azure-Proactive-Resiliency-Library-v2 policies"

### 🏛️ Azure Well-Architected Framework

* "List all services with Well-Architected Framework guidance"
* "What services have architectural guidance?"
* "Get Well-Architected Framework guidance for App Service"
* "What's the architectural guidance for Azure Cosmos DB?"

### 📊 Azure Workbooks

* "List all workbooks in resource group 'my-resource-group'"
* "Show details and content of workbook with resource ID '<workbook_resource_id>'"
* "Create a new workbook named 'Cost Analysis' in resource group 'my-resource-group'"
* "Update workbook 'my-workbook-id' with new dashboard visualization content"
* "Delete workbook 'my-workbook-id' from resource group 'my-resource-group'"

## Complete List of Supported Azure Services

The Azure MCP Server provides tools for interacting with **45+ Azure service areas**:

- 🧮 **Microsoft Foundry** - AI model management, AI model deployment, and knowledge index management
- 📊 **Azure Advisor** - Advisor recommendation records, aggregate summaries, lifecycle state management, and recommendation metadata
- 🎤 **Azure AI Services Speech** - Speech-to-text recognition and text-to-speech synthesis
- ⚙️ **Azure App Configuration** - Configuration management
- 🕸️ **Azure App Service** - Web app hosting
- 🛡️ **Azure Backup** - Recovery Services vault management, backup policies, protection, jobs, recovery points, governance, and disaster recovery
- 🛡️ **Azure Best Practices** - Secure, production-grade guidance
- 🖥️ **Azure CLI Generate** - Generate Azure CLI commands from natural language
- 📞 **Azure Communication Services** - SMS messaging and communication
- � **Azure Compute** - Virtual Machine, Virtual Machine Scale Set, and Disk management
- �🔐 **Azure Confidential Ledger** - Tamper-proof ledger operations
- 📦 **Azure Container Apps** - Container hosting
- 📦 **Azure Container Registry (ACR)** - Container registry management
- 📊 **Azure Cosmos DB** - NoSQL database operations
- **Azure Data Manager for Energy** - Health checks and OSDU schema, record search, retrieval, and version history operations
- 🧮 **Azure Data Explorer** - Analytics queries and KQL
- 🐬 **Azure Database for MySQL** - MySQL database management
- 🐘 **Azure Database for PostgreSQL** - PostgreSQL database management
- 🔧 **Azure Device Provisioning Service** - Resource configuration, onboarding validation, bounded cohort status, and single-device registration diagnosis
- 🏭 **Azure Device Registry** - Device Registry namespace management
- 📊 **Azure Event Grid** - Event routing and management
- ⚡ **Azure Event Hubs** - Namespace, event hub, and consumer group management
- 📁 **Azure File Shares** - Azure managed file share operations
- 🔎 **Foundry IQ (Azure AI Search)** - Search engine/vector database operations
- ⚡ **Azure Functions** - Function App management and functions project files, language support, and templates source code
- 💡 **Azure Insights** - Derive infrastructure insights from Azure Resource Graph patterns
- 🌐 **Azure IoT Hub** - IoT Hub resource discovery, details, routing endpoint health, and routing diagnostics
- 🏭 **Azure IoT Operations** - IoT Operations instance discovery and details
- 🔑 **Azure Key Vault** - Secrets, keys, and certificates
- ☸️ **Azure Kubernetes Service (AKS)** - Container orchestration
- 📦 **Azure Load Testing** - Performance testing
- 🚀 **Azure Managed Grafana** - Monitoring dashboards
- 🗃️ **Azure Managed Lustre** - High-performance Lustre filesystem operations and expansion job management
- 🏪 **Azure Marketplace** - Product discovery
- 🔄 **Azure Migrate** - Platform Landing Zone generation and modification guidance
- 📈 **Azure Monitor** - Log queries, Basic and Auxiliary table search, custom log ingestion upload and validation, metrics, distributed tracing, health models, health monitoring, and instrumentation onboarding/migration workflow for local applications
- 💾 **Azure NetApp Files** - Enterprise file storage account and capacity pool management
- ⚖️ **Azure Policy** - Policies set to enforce organizational standards
- ⚙️ **Azure Native ISV Services** - Third-party integrations
- 🛡️ **Azure Quick Review CLI** - Compliance scanning (requires the Azure Quick Review CLI (`azqr`) v3.0.0 or later installed and available on `PATH`)
- 📊 **Azure Quota** - Resource quota and usage management
- 💲 **Azure Retail Pricing** - Retail pricing, reservation terms, and SKU cost lookup
- 🎭 **Azure RBAC** - Access control management
- 🔴 **Azure Redis Cache** - In-memory data store
- 🛡️ **Azure Resilience Management** - Resilience goal assignment lifecycle, zonal capacity recommendations, goal resource rediscovery, participation and attestation, usage plans, usage plan enrollments, recovery plans, recovery plan resources, recovery plan readiness checks, recovery jobs, recovery job resources, drills, drill resources, drill runs, drill run resources, recovery operations, and recovery plan failover validation
- 🧭 **Azure Resiliency Agent** - Conversational resiliency guidance, architecture and infrastructure-as-code workflows, deployed zonal-resiliency assessment and remediation, Application Discovery, Service Groups, Goals, Usage Plans, Data Resiliency, drills, and Recovery Plans
- 🏗️ **Azure Resource Groups** - Resource organization
- 🚌 **Azure Service Bus** - Message queuing
- 🧵 **Azure Service Fabric** - Managed cluster node operations
- 🏥 **Azure Service Health** - Resource health status and availability
- 📶 **Azure SignalR Service** - SignalR service runtime management, network ACLs, and configuration
- 🗄️ **Azure SQL Database** - Relational database management
- 🗄️ **Azure SQL Elastic Pool** - Database resource sharing
- 🗄️ **Azure SQL Server** - Server administration
- 🤖 **Azure SRE Agent** - SRE Agent investigations, sub-agents, connectors, hooks, threads, scheduled tasks, incidents, workflows, memories, and remediation plans
- 💾 **Azure Storage** - Blob storage and Storage Intelligence disk performance diagnostics
-  **Azure Storage Sync** - Azure File Sync management operations
- 📋 **Azure Subscription** - Subscription management
- 🏗️ **Azure Terraform** - Terraform provider documentation, Azure Verified Modules, resource export, and policy validation
- 🏗️ **Azure Terraform Best Practices** - Infrastructure as code guidance
- 🖥️ **Azure Virtual Desktop** - Virtual desktop infrastructure
- 🏛️ **Azure Well-Architected Framework** - Architectural best practices and design patterns
- 📊 **Azure Workbooks** - Custom visualizations
- 🏗️ **Bicep** - Azure resource templates
- 🏗️ **Cloud Architect** - Guided architecture design

# Support and Reference

## Documentation

- See our [official documentation on learn.microsoft.com](https://learn.microsoft.com/azure/developer/azure-mcp-server/) to learn how to use the Azure MCP Server to interact with Azure resources through natural language commands from AI agents and other types of clients.
- For additional command documentation and examples, see [Azure MCP Commands](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/docs/azmcp-commands.md).
- Use [Prompt Templates](https://github.com/microsoft/mcp/blob/main/docs/prompt-templates.md) to set tenant and subscription context once at the beginning of your Copilot session, avoiding repetitive information in subsequent prompts.

## Feedback and Support

- Check the [Troubleshooting guide](https://aka.ms/azmcp/troubleshooting) to diagnose and resolve common issues with the Azure MCP Server.
- Review the [Known Issues](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/KNOWN-ISSUES.md) for current limitations and workarounds.
- For advanced troubleshooting, you can enable [support logging](https://github.com/microsoft/mcp/blob/main/servers/Azure.Mcp.Server/TROUBLESHOOTING.md#support-logging) using the `--dangerously-write-support-logs-to-dir` option.
- We're building this in the open. Your feedback is much appreciated, and will help us shape the future of the Azure MCP server.
    - 👉 [Open an issue](https://github.com/microsoft/mcp/issues) in the public GitHub repository — we’d love to hear from you!

## Security

Your credentials are always handled securely through the official [Azure Identity SDK](https://github.com/Azure/azure-sdk-for-net/blob/main/sdk/identity/Azure.Identity/README.md) - **we never store or manage tokens directly**.

MCP as a phenomenon is very novel and cutting-edge. As with all new technology standards, consider doing a security review to ensure any systems that integrate with MCP servers follow all regulations and standards your system is expected to adhere to. This includes not only the Azure MCP Server, but any MCP client/agent that you choose to implement down to the model provider.

You should follow Microsoft security guidance for MCP servers, including enabling Entra ID authentication, secure token management, and network isolation. Refer to [Microsoft Security Documentation](https://learn.microsoft.com/azure/api-management/secure-mcp-servers) for details.

## Permissions and Risk

MCP clients can invoke operations based on the user’s Azure RBAC permissions. Autonomous or misconfigured clients may perform destructive actions. You should review and apply least-privilege RBAC roles and implement safeguards before deployment. Certain safeguards, such as flags to prevent destructive operations, are not standardized in the MCP specification and may not be supported by all clients.

## Data Collection

<!-- remove-section: start vsix remove_data_collection_section_content -->
The software may collect information about you and your use of the software and send it to Microsoft. Microsoft may use this information to provide services and improve our products and services. You may turn off the telemetry as described in the repository. There are also some features in the software that may enable you and Microsoft to collect data from users of your applications. If you use these features, you must comply with applicable law, including providing appropriate notices to users of your applications together with a copy of Microsoft's [privacy statement](https://www.microsoft.com/privacy/privacystatement). You can learn more about data collection and use in the help documentation and our privacy statement. Your use of the software operates as your consent to these practices.
<!-- remove-section: end remove_data_collection_section_content -->
<!-- insert-section: vsix {{The software may collect information about you and your use of the software and send it to Microsoft. Microsoft may use this information to provide services and improve our products and services. You may turn off the telemetry by following the instructions [here](https://code.visualstudio.com/docs/configure/telemetry#_disable-telemetry-reporting).}} -->

<!-- remove-section: start vsix remove_telemetry_config_section -->
### Telemetry Configuration

Telemetry collection is on by default. The server supports two telemetry streams:

1. **User-provided telemetry**: If you configure your own Application Insights connection string via the `APPLICATIONINSIGHTS_CONNECTION_STRING` environment variable, telemetry will be sent to your Application Insights resource.

2. **Microsoft telemetry**: By default, telemetry is also sent to Microsoft to help improve the product. This can be disabled separately from user-provided telemetry. See [Disabling All Telemetry](#disabling-all-telemetry) section below for more details.

#### Disabling All Telemetry

To disable all telemetry collection (both user-provided and Microsoft), set the environment variable `AZURE_MCP_COLLECT_TELEMETRY` to `false`:

```bash
export AZURE_MCP_COLLECT_TELEMETRY=false
```

#### Disabling Microsoft Telemetry Only

To disable only Microsoft telemetry collection while keeping your own Application Insights telemetry active, set the environment variable `AZURE_MCP_COLLECT_TELEMETRY_MICROSOFT` to `false`:

```bash
export AZURE_MCP_COLLECT_TELEMETRY_MICROSOFT=false
```

> **Note:** For MCPB bundle installs, use the **Collect Telemetry** and **Collect Microsoft Telemetry** extension settings instead. The bundle always sets these variables, overriding values from your shell environment.
<!-- remove-section: end remove_telemetry_config_section -->

## Compliance Responsibility

This MCP server may interact with clients and services outside Microsoft compliance boundaries. You are responsible for ensuring that any integration complies with applicable organizational, regulatory, and contractual requirements.

## Third Party Components

This MCP server may use or depend on third party components. You are responsible for reviewing and complying with the licenses and security posture of any third-party components.

## Export Control

Use of this software must comply with all applicable export laws and regulations, including U.S. Export Administration Regulations and local jurisdiction requirements.

## No Warranty / Limitation of Liability

This software is provided “as is” without warranties or conditions of any kind, either express or implied. Microsoft shall not be liable for any damages arising from use, misuse, or misconfiguration of this software.

## Contributing

We welcome contributions to the Azure MCP Server! Whether you're fixing bugs, adding new features, or improving documentation, your contributions are welcome.

Please read our [Contributing Guide](https://github.com/microsoft/mcp/blob/main/CONTRIBUTING.md) for guidelines on:

* 🛠️ Setting up your development environment
* ✨ Adding new commands
* 📝 Code style and testing requirements
* 🔄 Making pull requests


## Code of Conduct

This project has adopted the
[Microsoft Open Source Code of Conduct](https://opensource.microsoft.com/codeofconduct/).
For more information, see the
[Code of Conduct FAQ](https://opensource.microsoft.com/codeofconduct/faq/)
or contact [open@microsoft.com](mailto:open@microsoft.com)
with any additional questions or comments.
