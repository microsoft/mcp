# Copyright (c) Microsoft Corporation.
# Licensed under the MIT License.

BeforeAll {
    $generator = Join-Path $PSScriptRoot 'Update-AzCommandsMetadata.ps1'
    $no = [char]0x274C
    $yes = [char]0x2705
    $sendMetadata = "$no Destructive | $no Idempotent | $no OpenWorld | $no ReadOnly | $no Secret | $no LocalRequired"
    $readMetadata = "$no Destructive | $yes Idempotent | $no OpenWorld | $yes ReadOnly | $no Secret | $no LocalRequired"
}

Describe 'Command metadata generation' {
    BeforeEach {
        $fixture = Join-Path $TestDrive ([guid]::NewGuid().ToString('N'))
        $workingDirectory = Join-Path $fixture 'nested\run'
        New-Item -ItemType Directory -Path $workingDirectory -Force | Out-Null
        $executable = Join-Path $fixture 'azmcp.ps1'
        $document = Join-Path $fixture 'azmcp-commands.md'
        @'
param([string]$Group, [string]$Command)
if ($Group -ne 'tools' -or $Command -ne 'list') {
    throw 'Unexpected command'
}
$read = @{
    destructive = @{ value = $false }
    idempotent = @{ value = $true }
    openWorld = @{ value = $false }
    readOnly = @{ value = $true }
    secret = @{ value = $false }
    localRequired = @{ value = $false }
}
$send = @{
    destructive = @{ value = $false }
    idempotent = @{ value = $false }
    openWorld = @{ value = $false }
    readOnly = @{ value = $false }
    secret = @{ value = $false }
    localRequired = @{ value = $false }
}
@{
    status = 200
    results = @(
        @{ command = 'servicebus queue list'; metadata = $read }
        @{ command = 'servicebus send'; metadata = $send }
        @{ command = 'servicebus queue peek'; metadata = $read }
    )
} | ConvertTo-Json -Depth 6
'@ | Set-Content -LiteralPath $executable
        @'
# Command reference

```bash
azmcp servicebus queue list --namespace example.servicebus.windows.net
```

#### Send messages (MCP)

`servicebus_send` accepts messages.

#### Peek queue messages (MCP)

`servicebus_queue_peek` inspects queues.

`unknown_tool` is not a registered command.
'@ | Set-Content -LiteralPath $document
        $previousLocation = Get-Location
        Set-Location -LiteralPath $workingDirectory
    }

    AfterEach {
        Set-Location -LiteralPath $previousLocation
    }

    It 'preserves CLI examples and generates their current metadata' {
        & $generator -AzmcpPath $executable -DocsPath $document | Out-Null

        $content = Get-Content -LiteralPath $document -Raw
        $content | Should -Match ([regex]::Escape("# $readMetadata") + '\r?\nazmcp servicebus queue list')
        $content | Should -Match 'azmcp servicebus queue list --namespace example\.servicebus\.windows\.net'
    }

    It 'generates all flags for MCP-only tools without annotating unknown names' {
        & $generator -AzmcpPath $executable -DocsPath $document | Out-Null

        $content = Get-Content -LiteralPath $document -Raw
        $content | Should -Match ([regex]::Escape("> $sendMetadata") + '\r?\n\r?\n`servicebus_send`')
        $content | Should -Match ([regex]::Escape("> $readMetadata") + '\r?\n\r?\n`servicebus_queue_peek`')
        $content | Should -Not -Match '(?m)^> [^\r\n]+\r?\n\r?\n`unknown_tool`'
    }

    It 'replaces stale MCP flags without duplicating metadata or blank lines' {
        $content = Get-Content -LiteralPath $document -Raw
        $content.Replace('`servicebus_send`', "> $yes Destructive`n`n" + '`servicebus_send`') |
            Set-Content -LiteralPath $document
        & $generator -AzmcpPath $executable -DocsPath $document | Out-Null
        $firstHash = (Get-FileHash -LiteralPath $document).Hash
        & $generator -AzmcpPath $executable -DocsPath $document | Out-Null

        (Get-FileHash -LiteralPath $document).Hash | Should -Be $firstHash
        $content = Get-Content -LiteralPath $document -Raw
        $content | Should -Match ([regex]::Escape("> $sendMetadata") + '\r?\n\r?\n`servicebus_send`')
        @([regex]::Matches($content, '(?m)^> ')).Count | Should -Be 2
    }
}
