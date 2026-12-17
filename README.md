# Smaller Track

Smaller Track is a Windows utility that widens the palm-rejection zones on the ASUS ROG Zephyrus G16 (2026, GU606). It sets the left edge to 10% and the right edge to 20% of the touchpad width. Some touches and clicks near the edges may still register.

## Use Smaller Track

1. Download `SmallerTrack.exe` from the [latest GitHub release](https://github.com/tomengland/smaller-track/releases/latest).
2. Open it, select **Apply**, and approve the Windows administrator prompt.
3. Restart Windows to load the settings.

To undo the change, open the app, select **Restore original settings**, approve the prompt, and restart Windows. The app saves the original edge settings the first time you apply the preset and keeps that backup if you apply the preset again.

The preset is sized for the Zephyrus G16 (2026) touchpad, which reports a 147.50 mm width, so the left zone is 14.75 mm and the right zone is 29.50 mm. Results may vary on other devices. The app writes the `SuperCurtainLeft` and `SuperCurtainRight` values (in 0.01 mm) under `HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows\CurrentVersion\PrecisionTouchPad`.

## Build from source

The app targets .NET Framework 4 and builds as a 64-bit x64 executable for Intel and AMD Windows laptops such as the Zephyrus G16. From PowerShell in the repository directory, run the C# compiler that comes with Windows:

```powershell
& "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe" `
  /nologo /target:winexe /platform:x64 /out:SmallerTrack.exe `
  /reference:System.Drawing.dll /reference:System.Windows.Forms.dll `
  SmallerTrack.cs
```
