#Requires -Version 7

function Set-McpbEntryPointPermissions {
    param(
        [Parameter(Mandatory)] [string] $Path,
        [Parameter(Mandatory)] [string] $EntryPoint,
        [Parameter(Mandatory)] [string] $OperatingSystem
    )

    if ($OperatingSystem -notin 'macos', 'linux') {
        return
    }

    # mcpb.cli 0.3.5 packs the launcher as 0644 even when the input is executable.
    # Fix only the manifest entry point in the unsigned bundle, before ESRP signing.
    $archive = [System.IO.Compression.ZipFile]::Open($Path, 'Update')
    try {
        $entry = $archive.GetEntry($EntryPoint)
        if (!$entry) {
            throw "MCPB entry point '$EntryPoint' not found in '$Path'."
        }

        # ZIP stores the Unix mode in the upper 16 bits. Add execute bits (0644 -> 0755).
        $executeBits = [Convert]::ToInt32('111', 8)
        $entry.ExternalAttributes = $entry.ExternalAttributes -bor ($executeBits -shl 16)
    }
    finally {
        $archive.Dispose()
    }
}
