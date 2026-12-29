BeforeAll {
    . "$PSScriptRoot/McpbHelpers.ps1"
}

Describe 'Set-McpbEntryPointPermissions' {
    BeforeEach {
        $bundle = Join-Path $TestDrive "$([guid]::NewGuid()).mcpb"
        $fileAttributes = ([Convert]::ToInt32('100644', 8) -shl 16) -bor 0x20
        $archive = [System.IO.Compression.ZipFile]::Open($bundle, 'Create')
        try {
            foreach ($name in 'server/launcher', 'server/library.dll', 'manifest.json') {
                $archive.CreateEntry($name).ExternalAttributes = $fileAttributes
            }
        }
        finally {
            $archive.Dispose()
        }
    }

    It 'makes only the entry point executable for <os>' -ForEach @(@{ os = 'macos' }, @{ os = 'linux' }) {
        Set-McpbEntryPointPermissions -Path $bundle -EntryPoint 'server/launcher' -OperatingSystem $os

        $archive = [System.IO.Compression.ZipFile]::OpenRead($bundle)
        try {
            $expected = ([Convert]::ToInt32('100755', 8) -shl 16) -bor 0x20
            $archive.GetEntry('server/launcher').ExternalAttributes | Should -Be $expected
            $archive.GetEntry('server/library.dll').ExternalAttributes | Should -Be $fileAttributes
            $archive.GetEntry('manifest.json').ExternalAttributes | Should -Be $fileAttributes
        }
        finally {
            $archive.Dispose()
        }
    }

    It 'leaves Windows bundles unchanged' {
        $before = (Get-FileHash $bundle).Hash
        Set-McpbEntryPointPermissions -Path $bundle -EntryPoint 'server/launcher' -OperatingSystem windows
        (Get-FileHash $bundle).Hash | Should -Be $before
    }

    It 'rejects a missing Unix entry point before signing' {
        { Set-McpbEntryPointPermissions -Path $bundle -EntryPoint 'server/missing' -OperatingSystem linux } |
            Should -Throw '*server/missing*not found*'
    }
}
