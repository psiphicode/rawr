# Ranni's All Weapons Randomizer (RAWR)

RAWR is an open-source Windows application for Elden Ring challenge runs. Created for the challenge of beating the game with all 705 weapons/spells/ashes of war, it brings random challenge selection, mod preparation, an in-game overlay, and completion tracking into one application.

Commissioned by **bushy** and made by **psiphicode**. AI assistance was used to create the application. The Ranni artwork was **drawn by hand by LoelesShade**.

## Downloads

Release bundles are planned for **GitHub Releases only**. The application, custom mod resources, overlay, and Mod Engine 3 are packaged together.

- [GitHub Releases](https://github.com/psiphicode/rawr/releases)

## Features

- **Choose your challenge pool:** weapons, damaging ashes of war, damaging sorceries, damaging incantations, or all eligible items together. Weapon draws can also be restricted to one class.
- **Preview your draw:** keep a selection or roll again before committing to a run. Ash of war challenges support selecting a starting weapon with the ash already applied.
- **Choose a victory condition:** Any %, All Remembrances, Two Gods, or Four Gods (including Bayle and Malenia). The selection configures the overlay's victory targets.
- **Prepare and launch:** generate the selected challenge's mod files and overlay configuration, then launch Elden Ring from the app.
- **Track your collection:** view completion progress and run history, and manage which items remain eligible for future draws.
- **See run information in-game:** the bundled overlay displays the challenge alongside run metrics such as boss progress, in-game time, and deaths. It appears inside the game and does not require an OBS browser source.

The custom mod is designed to reduce repeated travel and setup through accelerated grace access and milestone-based build progression, while preserving the combat challenges of each run.

## Getting started

Use a complete release bundle on Windows with Elden Ring and Shadow of the Erdtree installed through Steam. Keep Steam open when launching a run.

1. Extract `Rawr-win-x64.zip` into a folder where RAWR can write files. The archive contains `Rawr.exe` and `Resources`; keep them together.
2. Open `Rawr.exe` and choose a challenge pool and victory condition on the **Run** page.
3. Select **Randomize item**, review the result, and select **Confirm selection** when you are ready.
4. Select **Prepare mod files** and wait for preparation to finish.
5. With Elden Ring closed, select **Launch Elden Ring**.
6. After your run, record the outcome using **Complete run** or **Abandon run** in RAWR.

Completion is recorded manually in the application. An abandoned item stays excluded from future draws until you restore it in **Collection**.

## Saves and local data

RAWR launches the game offline through the bundled Mod Engine 3 using a dedicated `RAWR.sl2` save. Before launching, it backs up existing RAWR saves from the game's Steam account save folders.

| Location | Contents |
| --- | --- |
| `current-run` beside the application | Prepared mod files and launch profile. Preparing another run replaces this folder. |
| `%LOCALAPPDATA%\RAWR` | Run history, completion records, and overlay settings. |
| `%LOCALAPPDATA%\RAWR\backups\saves` | Backups of the dedicated RAWR save, grouped by account. |
| `%APPDATA%\EldenRing\<Steam account ID>\RAWR.sl2` | Dedicated game save used by RAWR. |

If preparation or launch reports missing bundled resources, restore the complete release bundle. Prepared files are checked for changes before launch, so keep the generated `current-run` files intact.

## Development

RAWR uses C# and .NET 10, with a WPF desktop host, a Blazor UI, and SQLite storage. The SDK selection is defined in `global.json`.

Building requires Windows and the .NET 10 SDK. Running the desktop UI also requires the Microsoft Edge WebView2 Runtime.

A source checkout alone does not include all required runtime resources. Before building, supply the external files at the paths referenced by `src/Rawr.Desktop/Rawr.Desktop.csproj`: the static mod files, overlay, and Mod Engine 3 binaries under `Resources`. In particular, the build copies the static mod's `regulation.bin`, so these resources are needed for building as well as preparing and launching runs.

RAWR includes the SoulsFormats source it needs in `vendor/SoulsFormats` and the two regulation definitions in `Resources/ParamDefs`. A standard clone includes both.

```powershell
git clone https://github.com/psiphicode/rawr.git
cd rawr
```

After supplying the resources described above:

```powershell
dotnet restore Rawr.sln
dotnet build Rawr.sln
dotnet test Rawr.sln
dotnet run --project src/Rawr.Desktop/Rawr.Desktop.csproj
```

| Project | Responsibility |
| --- | --- |
| `Rawr.Core` | Challenge selection and run lifecycle. |
| `Rawr.Infrastructure` | Catalogs, persistence, overlay settings, and run preparation and launch. |
| `Rawr.ModBuilder` | Regulation file generation. |
| `Rawr.UI` | Shared Blazor pages and components. |
| `Rawr.Desktop` | Windows application host and service configuration. |

### Publish the Windows release in Visual Studio

1. Open `Rawr.sln` with the .NET desktop development workload and .NET 10 SDK installed. Close Elden Ring so the packaging check can prepare a test run.
2. Select **Release** in the solution toolbar. In Solution Explorer, right-click **Rawr.Desktop**, choose **Publish**, select the existing **ReleaseZip** profile, and click **Publish**.
3. When publishing succeeds, open `artifacts/release/Rawr-win-x64.zip` in the repository. The ZIP contains `Rawr.exe` and `Resources/` at its root. The unpacked build is in `artifacts/release/win-x64/`.

The profile builds a self-contained Windows x64 executable and runs the same preparation check as `./tools/Publish-Release.ps1`. Use the ZIP for distribution. **Build Solution** produces the normal development output.

## Credits

- **bushy:** commissioned the project.
- **psiphicode:** created the application and mod project, with AI assistance used in application development.
- **LoelesShade:** created the hand-drawn Ranni artwork.
- **Third-party projects:** RAWR uses Mod Engine 3 and Joseph Anderson's SoulsFormats with modifications from Smithbox. The SoulsFormats source subset and the two parameter definitions come from [EldenRingParamsEditor at aae7701](https://github.com/ignitesouls/EldenRingParamsEditor/tree/aae7701ba8d6ca25005e8dd4fafe6f2e10cec0c6). See the [Andre license](vendor/SoulsFormats/LICENSE).

## License

See [LICENSE](LICENSE) for the repository's GNU General Public License v3 text. Third-party components retain their respective licenses.
