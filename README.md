# Yig‘ilish for Windows

Yig‘ilish is a Windows x64 desktop client for the Jitsi Meet service at https://suhbat.umarkaz.uz. It opens invitations, supports the yigilish URI scheme and saves preferences in the current Windows profile.

## Build

Run ./windows/build.ps1 in PowerShell on Windows. The build produces a per-user MSI installer, a portable ZIP and SHA-256 checksums under windows/release. The MSI adds Start menu and desktop shortcuts. Microsoft Edge WebView2 Runtime is required to run the client.

The public source snapshot includes only the Windows client and its build inputs. The local-server option uses a loopback address. Microsoft WebView2 binaries are downloaded from the official NuGet package by the build and retain their Microsoft signatures.

## Privacy

When an invitation is opened, the client connects to the meeting server to load the room. Camera and microphone access is controlled by Windows and WebView2. The client stores browser data and its server preference under the current user's LocalAppData directory.

## Code signing status

The build produces unsigned application and MSI artifacts unless an authorized signing identity is configured. This project has not yet been accepted by SignPath Foundation. SignPath approval and provenance configuration must be completed before a signed release is produced.
