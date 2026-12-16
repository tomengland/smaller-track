# Smaller Track

Smaller Track is a Windows utility that widens the palm-rejection zones on the ASUS Vivobook S16 (Snapdragon X2 Elite). It sets the left edge to 10% and the right edge to 20% of the touchpad width. Some touches and clicks near the edges may still register.

## Use Smaller Track

1. Download `SmallerTrack.exe` from the [latest GitHub release](https://github.com/tomengland/smaller-track/releases/latest).
2. Open it, check that the touchpad width it shows looks right, select **Apply**, and approve the Windows administrator prompt.
3. Restart Windows to load the settings.

To undo the change, open the app, select **Restore original settings**, approve the prompt, and restart Windows. The app saves the original edge settings the first time you apply the preset and keeps that backup if you apply the preset again.

The app reads the touchpad's physical width from the size it reports to Windows, so the percentages also work on other precision touchpads. It writes the `SuperCurtainLeft` and `SuperCurtainRight` values (in 0.01 mm) under `HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\PrecisionTouchPad`.

## Build from source

The app targets .NET Framework 4 and builds as AnyCPU, so it runs natively on ARM64 (Snapdragon) Windows 11, which ships .NET Framework 4.8.1 with Arm64 support, as well as on x64. From PowerShell in the repository directory, run the C# compiler that comes with Windows:

```powershell
$csc = @("FrameworkArm64", "Framework64", "Framework") |
  ForEach-Object { "$env:WINDIR\Microsoft.NET\$_\v4.0.30319\csc.exe" } |
  Where-Object { Test-Path $_ } | Select-Object -First 1
& $csc /nologo /target:winexe /platform:anycpu /out:SmallerTrack.exe `
  /reference:System.Drawing.dll /reference:System.Windows.Forms.dll `
  SmallerTrack.cs
```
