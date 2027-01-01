# Install tvtLobby Mission Editor

Download the Mission Editor ZIP from [GitHub Releases](https://github.com/Drewmaster/tvtLobby-MissionEditor/releases/latest).

**Use Mission Editor 1.0.18 with tvtLobby 1.0.47.** Restart Workbench after updating the addon. To use vertical zone limits and the new mission end conditions, replace the installed editor folder with the one in this ZIP even if your older version still opens.

1. Open your saved mission in Workbench with **tvtLobby** enabled as a dependency.
2. Click **tvtLobby Mission Editor** in the World Editor toolbar or select **Plugins → tvtLobby: Mission Editor**. In the dialog, click **Open install folder**.
3. Extract the **tvtLobby-MissionEditor** folder from the ZIP into the folder that opens. If the folder does not open, click **Copy install path** and paste the path into File Explorer. The application should be at `profile\tvtLobby-MissionEditor\bin\tvtLobby.MissionEditor.exe`.
4. In the main Workbench window, go to **File → Options → General → Net API**. Turn on **Enabled**, leave **Port** at **5775**, and click **OK**.
5. Click **tvtLobby Mission Editor** again. If the editor is already open, click **Refresh**.

Workbench and Mission Editor connect on the same PC. Your default firewall and router settings are sufficient. If you use a custom port, enter the same number in the Mission Editor plug-in settings.

If Workbench reports that it prepared a session but could not start the editor, keep Workbench open and double-click `bin\tvtLobby.MissionEditor.exe` in the installed folder.

## Export a project for the website

Click **Export project** next to **Save mission** and confirm the save. This applies pending edits, saves the current mission and world, and opens File Explorer with the ZIP selected in **Documents → tvtLobby Exports**. Each export gets a new file. Review it before uploading it to the website.

The ZIP contains the whole source project, including other saved missions and scripts. It excludes hidden files, local caches, logs, common backup files and archives. Save any other worlds first. Use a single source project with one .gproj, up to 10,000 files, 512 MB before compression and 128 MB compressed.

## Update

Restart Workbench after updating the tvtLobby addon. If Workbench reports an incompatible or incomplete package, close Mission Editor and click **Delete old version**. This keeps the old package as a backup and opens the install folder. Extract the new **tvtLobby-MissionEditor** folder there and click **Mission Editor** again.

With earlier addon versions, open the install folder and replace **tvtLobby-MissionEditor** manually. Your missions and drafts are stored separately.

## Compatibility and troubleshooting

| tvtLobby addon | Mission Editor package |
| --- | --- |
| 1.0.47 | 1.0.18 |
| 1.0.46 | 1.0.17 |
| 1.0.44–1.0.45 | 1.0.16 |
| 1.0.43 | 1.0.15 or 1.0.16 |
| 1.0.41–1.0.42 | 1.0.14 |
| 1.0.33–1.0.35 | 1.0.12 |
| 1.0.11–1.0.32 | 1.0.11 |
| 1.0.10 | 1.0.10 |
| 1.0.9 | 1.0.9 |
| 1.0.8 | [1.0.7](https://github.com/Drewmaster/tvtLobby-MissionEditor/releases/tag/v1.0.7) |
| 1.0.5–1.0.7 | [1.0.5](https://github.com/Drewmaster/tvtLobby-MissionEditor/releases/tag/v1.0.5) |

The editor version appears in its window title. If an update prompt still appears with the matching versions after restarting Workbench, send the full message and the latest Workbench `console.log` with your report. The log is normally in the newest folder under `Documents\My Games\ArmaReforgerWorkbench\logs`. Version 1.0.9 includes the loaded integration version and addon location in the message and log. You do not need to reinstall repeatedly or downgrade the editor to diagnose a mismatch.

The ZIP includes Microsoft's DirectXTex texture converter. [License](vendor/DirectXTex/LICENSE) · [Source and checksum](vendor/DirectXTex/source.json)
