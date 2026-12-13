<#
.SYNOPSIS
    Lists the files stored in a Godot 4 PCK and optionally filters them.

.DESCRIPTION
    Used to prove that a public build does not contain local/original assets.
    Read-only: reads the PCK directory table, does not unpack file contents.

    Supports pack directory format v4 (Godot 4.8: directory at the end of the file)
    and the older v2 layout (directory after the header).

.PARAMETER PckPath
    Path to the .pck file.

.PARAMETER Filter
    Wildcard filter applied to resource paths (Godot-style *, matches / too).
    Default "*" (everything).

.PARAMETER Summary
    Print per-top-level-directory counts and total size instead of every path.

.EXAMPLE
    ./scripts/pck-list.ps1 build/PVZGodotZP.pck -Filter 'assets_local*'
    # Expected: "0 matching entries" for a public build.

.EXAMPLE
    ./scripts/pck-list.ps1 build/PVZGodotZP.pck -Summary
#>
param(
    [Parameter(Mandatory = $true)]
    [string]$PckPath,
    [string]$Filter = "*",
    [switch]$Summary
)

$ErrorActionPreference = "Stop"
$resolved = (Resolve-Path -LiteralPath $PckPath).Path
$stream = [System.IO.File]::OpenRead($resolved)
$reader = [System.IO.BinaryReader]::new($stream)
try {
    $magic = [System.Text.Encoding]::ASCII.GetString($reader.ReadBytes(4))
    if ($magic -ne "GDPC") { throw "不是 Godot PCK（magic=$magic）：$resolved" }
    $packVersion = $reader.ReadUInt32()
    if ($packVersion -ne 2 -and $packVersion -ne 4) {
        throw "不支持的 PCK 目录版本 $packVersion（本工具支持 v2 与 v4）"
    }
    $engineVersion = "{0}.{1}.{2}" -f $reader.ReadUInt32(), $reader.ReadUInt32(), $reader.ReadUInt32()
    $packFlags = $reader.ReadUInt32()
    if ($packFlags -band 1) { throw "PCK 目录已加密，无法列出文件。" }

    $entries = [System.Collections.Generic.List[object]]::new()
    if ($packVersion -eq 4) {
        # v4 header: file_base (u64), directory_offset (u64), then data;
        # the directory table is stored at directory_offset and starts with file_count.
        $fileBase = $reader.ReadUInt64()
        $dirOffset = $reader.ReadUInt64()
        if ($dirOffset -lt 40 -or $dirOffset -ge $stream.Length) {
            throw "PCK v4 目录偏移非法：$dirOffset（文件长度 $($stream.Length)）"
        }
        [void]$stream.Seek([int64]$dirOffset, [System.IO.SeekOrigin]::Begin)
        $count = $reader.ReadUInt32()
        for ($i = 0; $i -lt $count; $i++) {
            $pathSize = $reader.ReadUInt32()
            $path = [System.Text.Encoding]::UTF8.GetString($reader.ReadBytes([int]$pathSize)).TrimEnd([char]0)
            $offset = $reader.ReadUInt64()
            $size = $reader.ReadUInt64()
            $md5 = $reader.ReadBytes(16)
            $flags = $reader.ReadUInt32()
            $entries.Add([pscustomobject]@{
                Path = $path; Size = [int64]$size; Offset = [int64]$offset
                Md5 = ([System.BitConverter]::ToString($md5)).Replace("-", "").ToLowerInvariant(); Flags = $flags
            })
        }
    }
    else {
        # v2: file_base (u64), 16 reserved bytes, file_count, then entries.
        $fileBase = $reader.ReadUInt64()
        [void]$reader.ReadBytes(16)
        $count = $reader.ReadUInt32()
        for ($i = 0; $i -lt $count; $i++) {
            $pathLength = $reader.ReadUInt32()
            $path = [System.Text.Encoding]::UTF8.GetString($reader.ReadBytes([int]$pathLength))
            $padding = (4 - ($pathLength % 4)) % 4
            if ($padding -gt 0) { [void]$reader.ReadBytes([int]$padding) }
            $offset = $reader.ReadUInt64()
            $size = $reader.ReadUInt64()
            $md5 = $reader.ReadBytes(16)
            $flags = $reader.ReadUInt32()
            $entries.Add([pscustomobject]@{
                Path = $path; Size = [int64]$size; Offset = [int64]$offset
                Md5 = ([System.BitConverter]::ToString($md5)).Replace("-", "").ToLowerInvariant(); Flags = $flags
            })
        }
    }

    $selected = @($entries | Where-Object { $_.Path -like $Filter })
    Write-Host ("PCK     : {0}" -f $resolved)
    Write-Host ("Format  : v{0}; engine={1}; files={2}; data offset={3}" -f $packVersion, $engineVersion, $count, $fileBase)
    Write-Host ("Filter  : {0}; matching={1}" -f $Filter, $selected.Count)
    if (-not $Summary) {
        $selected | ForEach-Object { "{0,10}  {1}" -f $_.Size, $_.Path }
    }
    else {
        $selected |
            Group-Object { ($_.Path -split "/")[0] } |
            Sort-Object Name |
            ForEach-Object {
                $sum = ($_.Group | Measure-Object -Property Size -Sum).Sum
                "{0,-16} {1,6} files {2,12:N0} bytes" -f $_.Name, $_.Count, $sum
            }
        $total = ($selected | Measure-Object -Property Size -Sum).Sum
        "{0,-16} {1,6} files {2,12:N0} bytes" -f "TOTAL", $selected.Count, $total
    }
    if ($selected.Count -eq 0) { Write-Host "0 matching entries" }
}
finally {
    $reader.Dispose()
    $stream.Dispose()
}
