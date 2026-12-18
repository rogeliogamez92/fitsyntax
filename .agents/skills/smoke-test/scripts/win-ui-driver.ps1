<#
.SYNOPSIS
    Background-safe Windows smoke-test driver for FitSyntax (zero mouse movement, zero focus stealing).
.DESCRIPTION
    Communicates with FitSyntax's Windows DEBUG Named Pipe bridge (FitSyntaxSmokePipe)
    and captures occluded/background windows via DPI-aware Win32 PrintWindow.
    Compatible with Windows PowerShell 5.1+.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory = $true, Position = 0)]
    [ValidateSet("run", "stop", "status", "screenshot", "ping", "state", "tree", "nav", "tap", "type", "scroll")]
    [string]$Action,

    [string]$ExePath = "src\bin\Debug\net10.0-windows10.0.19041.0\win-x64\FitSyntax.exe",
    [string]$OutPath = "",
    [string]$Route = "",
    [string]$Text = "",
    [string]$Placeholder = "",
    [switch]$Exact,
    [switch]$Clear,
    [int]$Index = 0,
    [double]$Y = 300,
    [int]$TimeoutMs = 5000
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

Add-Type -AssemblyName System.Drawing

if (-not ("FitSyntaxBgWin32" -as [type])) {
    Add-Type @"
using System;
using System.Runtime.InteropServices;

public static class FitSyntaxBgWin32 {
    [StructLayout(LayoutKind.Sequential)]
    public struct RECT {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [DllImport("user32.dll")]
    public static extern bool SetProcessDPIAware();

    [DllImport("user32.dll")]
    public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

    public static void EnableDpiAwareness() {
        try {
            // DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = -4
            if (!SetProcessDpiAwarenessContext(new IntPtr(-4))) {
                SetProcessDPIAware();
            }
        } catch {
            try { SetProcessDPIAware(); } catch { }
        }
    }

    [DllImport("user32.dll")]
    public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("user32.dll")]
    public static extern bool IsIconic(IntPtr hWnd);

    [DllImport("user32.dll")]
    public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

    public const uint PW_RENDERFULLCONTENT = 0x00000002;
}
"@
}

[FitSyntaxBgWin32]::EnableDpiAwareness()

function Get-FitSyntaxProcess {
    Get-Process -Name "FitSyntax" -ErrorAction SilentlyContinue |
        Where-Object { $_.MainWindowHandle -ne [IntPtr]::Zero } |
        Select-Object -First 1
}

function Require-FitSyntaxWindow {
    $proc = Get-FitSyntaxProcess
    if (-not $proc) {
        throw "FitSyntax is not running with an active window. Launch it first as a daemon ('run')."
    }
    $rect = New-Object FitSyntaxBgWin32+RECT
    [void][FitSyntaxBgWin32]::GetWindowRect($proc.MainWindowHandle, [ref]$rect)
    [PSCustomObject]@{
        Process   = $proc
        Hwnd      = $proc.MainWindowHandle
        Left      = $rect.Left
        Top       = $rect.Top
        Width     = $rect.Right - $rect.Left
        Height    = $rect.Bottom - $rect.Top
        Minimized = [FitSyntaxBgWin32]::IsIconic($proc.MainWindowHandle)
    }
}

function Invoke-PipeCommand([hashtable]$Payload) {
    $json = $Payload | ConvertTo-Json -Compress
    $client = New-Object System.IO.Pipes.NamedPipeClientStream(".", "FitSyntaxSmokePipe", [System.IO.Pipes.PipeDirection]::InOut)
    try {
        $client.Connect($TimeoutMs)
        $utf8NoBom = New-Object System.Text.UTF8Encoding($false)
        $writer = New-Object System.IO.StreamWriter($client, $utf8NoBom)
        $writer.AutoFlush = $true
        $reader = New-Object System.IO.StreamReader($client, [System.Text.Encoding]::UTF8)

        $writer.WriteLine($json)
        $responseLine = $reader.ReadLine()
        if ([string]::IsNullOrWhiteSpace($responseLine)) {
            throw "Empty response from FitSyntaxSmokePipe."
        }
        $parsed = $responseLine | ConvertFrom-Json
        if (-not $parsed.ok) {
            throw ("Bridge error: {0}" -f $parsed.error)
        }
        return $parsed
    } finally {
        $client.Dispose()
    }
}

switch ($Action) {
    "run" {
        $resolved = (Resolve-Path $ExePath).Path
        $existing = Get-FitSyntaxProcess
        if ($existing) {
            Write-Output "FitSyntax is already running (PID $($existing.Id))."
            exit 0
        }
        Start-Process -FilePath $resolved -WorkingDirectory (Split-Path $resolved -Parent) -Wait
    }

    "stop" {
        $procs = Get-Process -Name "FitSyntax" -ErrorAction SilentlyContinue
        if ($procs) {
            $procs | Stop-Process -Force
            Write-Output ("Stopped {0} FitSyntax process(es)." -f @($procs).Count)
        } else {
            Write-Output "No running FitSyntax process found."
        }
    }

    "status" {
        $p = Get-FitSyntaxProcess
        if (-not $p) {
            Write-Output "NOT_RUNNING"
            exit 1
        }
        $win = Require-FitSyntaxWindow
        Write-Output ("RUNNING PID={0} HWND={1} Bounds=({2},{3},{4}x{5}) Minimized={6} Title='{7}'" -f $win.Process.Id, $win.Hwnd, $win.Left, $win.Top, $win.Width, $win.Height, $win.Minimized, $win.Process.MainWindowTitle)
    }

    "screenshot" {
        if ([string]::IsNullOrWhiteSpace($OutPath)) {
            throw "Specify -OutPath for screenshot."
        }
        $win = Require-FitSyntaxWindow
        if ($win.Minimized) {
            throw "FitSyntax window is minimized; PrintWindow cannot capture a minimized window. Keep it unminimized (it can stay behind other windows)."
        }
        $outDir = Split-Path $OutPath -Parent
        if ($outDir -and -not (Test-Path $outDir)) {
            New-Item -ItemType Directory -Path $outDir -Force | Out-Null
        }

        $bmp = New-Object System.Drawing.Bitmap($win.Width, $win.Height)
        $gfx = [System.Drawing.Graphics]::FromImage($bmp)
        try {
            $hdc = $gfx.GetHdc()
            try {
                $ok = [FitSyntaxBgWin32]::PrintWindow($win.Hwnd, $hdc, [FitSyntaxBgWin32]::PW_RENDERFULLCONTENT)
            } finally {
                $gfx.ReleaseHdc($hdc)
            }
            if (-not $ok) {
                throw "PrintWindow failed for HWND $($win.Hwnd)."
            }
            $bmp.Save($OutPath, [System.Drawing.Imaging.ImageFormat]::Png)
        } finally {
            $gfx.Dispose()
            $bmp.Dispose()
        }
        Write-Output ("SAVED {0} ({1}x{2})" -f (Resolve-Path $OutPath).Path, $win.Width, $win.Height)
    }

    "ping" {
        $res = Invoke-PipeCommand @{ cmd = "ping" }
        Write-Output ("OK route='{0}' page='{1}'" -f $res.route, $res.page)
    }

    "state" {
        $res = Invoke-PipeCommand @{ cmd = "state" }
        $res | ConvertTo-Json -Depth 4
    }

    "tree" {
        $res = Invoke-PipeCommand @{ cmd = "tree" }
        Write-Output ("PAGE={0} ROUTE={1}" -f $res.page, $res.route)
        foreach ($el in $res.elements) {
            $flags = @()
            if ($el.tappable) { $flags += "tap" }
            if ($el.editable) { $flags += "edit" }
            $flagStr = if ($flags.Count -gt 0) { " [" + ($flags -join ",") + "]" } else { "" }
            Write-Output ("  {0}{1}: '{2}'" -f $el.type, $flagStr, $el.text)
        }
    }

    "nav" {
        if ([string]::IsNullOrWhiteSpace($Route)) {
            throw "Specify -Route for nav (e.g. '//live', 'settings', '..')."
        }
        $res = Invoke-PipeCommand @{ cmd = "nav"; route = $Route }
        Write-Output ("NAV route='{0}' page='{1}'" -f $res.route, $res.page)
    }

    "tap" {
        if ([string]::IsNullOrWhiteSpace($Text)) {
            throw "Specify -Text for tap."
        }
        $res = Invoke-PipeCommand @{ cmd = "tap"; text = $Text; index = $Index; exact = [bool]$Exact }
        Write-Output ("TAPPED [{0}] '{1}' -> route='{2}' page='{3}'" -f $res.type, $res.tapped, $res.route, $res.page)
    }

    "type" {
        $value = if ($Clear) { "" } else { $Text }
        $payload = @{ cmd = "type"; text = $value }
        if (-not [string]::IsNullOrWhiteSpace($Placeholder)) {
            $payload["placeholder"] = $Placeholder
        }
        $res = Invoke-PipeCommand $payload
        Write-Output ("TYPED '{0}' into Entry(placeholder='{1}')" -f $res.text, $res.placeholder)
    }

    "scroll" {
        $res = Invoke-PipeCommand @{ cmd = "scroll"; y = $Y }
        Write-Output ("SCROLLED scrollY={0}" -f $res.scrollY)
    }
}
