# Notes

## Technical notes

### Project settings (LabelMakerPro.csproj)
- TargetFramework: net10.0-windows10.0.26100.0. Minimum Windows version: 10.0.17763.0.
- Platforms: x86, x64, ARM64, from the template. Only x64 is built and tested.
- PublishTrimmed and PublishAot: False in every configuration. The template had trimming on for everything except Debug. The publish profiles say nothing about either, so the csproj decides.
- PublishReadyToRun: False for Debug, True for everything else (template default).
- The three publish profiles are in git, as exceptions in .gitignore. They only name the platform and the output folder. Any other .pubxml stays ignored.

| Package | Version |
|-|-|
| Microsoft.WindowsAppSDK | 2.7.2 |
| Microsoft.Windows.SDK.BuildTools | 10.0.28000.3231 |
| Microsoft.Windows.SDK.BuildTools.WinApp | 0.9.0 |

### App name
- `Messages.AppName` sets the window title and the title bar. Package.appxmanifest has the same name in DisplayName (twice) and Description.
- The identity in Package.appxmanifest is still the one from the template. The Store values come in the packaging milestone.

### Crash log (CrashLog.cs, adapted from PDFMergeSplit)
- Packaged: `%LOCALAPPDATA%\Packages\<package family name>\LocalState\crash.log`. Not packaged: `%LOCALAPPDATA%\LabelMakerPro\crash.log`. Removing the app package also deletes the log.
- An entry has: time, app version, Windows version, context, exception type, code, message and stack trace, also of inner exceptions.
- App.xaml.cs calls `CrashLog.Start(this)` before anything else.
- Crashes on the UI thread, in async methods, timers, `RunLater` and other threads are logged, then a message is shown and the app closes with exit code 1. Before the window is there it closes without a message. Errors in tasks that nobody waited for are only logged.
- Privacy filter (`RemovePrivate`): text in quotes, paths, file names and the Windows user name become `<removed>`. Add the extension to `PathPattern` when the app gets a new file type. PDFMergeSplit never logs the message; here it is logged after the filter.
- The filter can't recognize label text that a message has without quotes. Use `withMessage: false` there.
- Above 100,000 bytes the oldest entries are dropped and about the newest 50,000 characters are kept, in whole entries.
- It can't see crashes inside WinUI itself. Look in the Windows event log too (Application Error).

### Command-line builds
In PowerShell, in the folder with LabelMakerPro.csproj:

```
& "C:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\MSBuild.exe" LabelMakerPro.csproj /restore /t:Rebuild /p:Configuration=Release /p:Platform=x64 /nr:false
```

- To test it packaged: register `bin\x64\<configuration>\net10.0-windows10.0.26100.0\win-x64\AppxManifest.xml` with `Add-AppxPackage -Register`, start it, and remove the package afterwards. This is not a signed .msix.
- This build does not copy `Assets` to `win-x64`. Copy the folder there before the start.
- Removing the package deletes its LocalState. Check first that no copy that the user works with is installed: it has the same identity.

## Safe-testing rules
- No real drag and drop on the desktop.
- No real print jobs to a physical printer.
- Test files go to a temp folder, never into the user's folders or `promo/`.
- Close every test copy and leftover process, and remove the test package. Only close what the test started.
- Light tests only.
- Temporary test code is removed completely before the commit.

## Test list
Every milestone:
- [ ] Debug and Release x64 build with 0 warnings and 0 errors.
- [ ] Debug copy and Release packaged copy open with the title "Label Maker Pro" and close cleanly.
- [ ] No crash.log appears after a normal open and close.
- [ ] No test process, test package or test code is left.

When CrashLog.cs changes, in the Release packaged copy with temporary test errors:
- [ ] Errors from async, a timer, `RunLater` and another thread are logged, the message is shown and the app closes.
- [ ] No quoted text, path, file name or user name is in the log.
- [ ] A log that is too large loses its oldest entries only.
