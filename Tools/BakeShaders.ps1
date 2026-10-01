# Rebuild a baked DXBC array from its checked-in HLSL. Windows D3DCompiler only;
# no game process, NGX runtime, or SDK installation is required.
param([ValidateSet('MvPs', 'FullscreenVs', 'DepthUpsamplePs')][string]$Shader = 'MvPs')
$ErrorActionPreference = 'Stop'
if (-not ('SeDlssShaderCompiler' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.Runtime.InteropServices;
public static class SeDlssShaderCompiler {
    [DllImport("d3dcompiler_47.dll", CharSet=CharSet.Ansi)]
    static extern int D3DCompile(byte[] source, UIntPtr length, string sourceName,
        IntPtr defines, IntPtr include, string entryPoint, string target,
        uint flags1, uint flags2, out IntPtr code, out IntPtr errors);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate IntPtr GetPointer(IntPtr self);
    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    delegate UIntPtr GetSize(IntPtr self);
    static byte[] ReadBlob(IntPtr blob) {
        var table = Marshal.ReadIntPtr(blob);
        var pointer = Marshal.GetDelegateForFunctionPointer<GetPointer>(
            Marshal.ReadIntPtr(table, 3*IntPtr.Size))(blob);
        var size = Marshal.GetDelegateForFunctionPointer<GetSize>(
            Marshal.ReadIntPtr(table, 4*IntPtr.Size))(blob);
        var bytes = new byte[checked((int)size.ToUInt64())];
        Marshal.Copy(pointer, bytes, 0, bytes.Length);
        return bytes;
    }
    public static byte[] Compile(byte[] source, string name, string entry, string target) {
        IntPtr code, errors;
        int result = D3DCompile(source, (UIntPtr)source.Length, name, IntPtr.Zero,
            IntPtr.Zero, entry, target, 0, 0, out code, out errors);
        try {
            if (result < 0) throw new InvalidOperationException(errors == IntPtr.Zero
                ? "D3DCompile failed: " + result
                : System.Text.Encoding.UTF8.GetString(ReadBlob(errors)));
            return ReadBlob(code);
        } finally {
            if (code != IntPtr.Zero) Marshal.Release(code);
            if (errors != IntPtr.Zero) Marshal.Release(errors);
        }
    }
}
'@
}
$taskSpecs = @{
    MvPs = @('Mv.hlsl', 'PSMain', 'ps_5_0')
    FullscreenVs = @('Fullscreen.hlsl', 'VSMain', 'vs_5_0')
    DepthUpsamplePs = @('DepthUpsample.hlsl', 'PSMain', 'ps_5_0')
}
$taskSpec = $taskSpecs[$Shader]
$taskRoot = Split-Path -Parent $PSScriptRoot
$taskSourcePath = Join-Path $taskRoot ('ClientPlugin/Dlss/Shaders/' + $taskSpec[0])
$taskOutputPath = Join-Path $taskRoot 'ClientPlugin/Dlss/ShaderBytecode.cs'
$taskBytes = [SeDlssShaderCompiler]::Compile([IO.File]::ReadAllBytes($taskSourcePath),
    $taskSpec[0], $taskSpec[1], $taskSpec[2])
$taskLines = for ($taskIndex = 0; $taskIndex -lt $taskBytes.Length; $taskIndex += 16) {
    '        ' + ($taskBytes[$taskIndex..([Math]::Min($taskIndex+15, $taskBytes.Length-1))] -join ', ') + ','
}
$taskText = [IO.File]::ReadAllText($taskOutputPath)
$taskPattern = '(?s)(internal static readonly byte\[\] ' + $Shader + '\s*=\s*\[).*?(\s*\];)'
$taskRegex = [regex]::new($taskPattern)
if ($taskRegex.Matches($taskText).Count -ne 1) { throw "Expected exactly one $Shader array" }
$taskBody = "`r`n" + ($taskLines -join "`r`n") + "`r`n    "
$taskText = $taskRegex.Replace($taskText, [System.Text.RegularExpressions.MatchEvaluator]{
    param($taskMatch)
    $taskMatch.Groups[1].Value + $taskBody + '];'
})
[IO.File]::WriteAllText($taskOutputPath, $taskText, [Text.UTF8Encoding]::new($false))
Write-Output "Rebuilt $Shader from $($taskSpec[0]): $($taskBytes.Length) bytes"
