# Mission Editor changelog

## Unreleased

## 1.0.19

Use with tvtLobby 1.0.48. This release keeps protocol 3.

- New missions show recent kills to spectators by default. Spectators can hide the feed in their settings.
- In **Advanced settings → Spectator → Information**, choose whether spectators can see the killfeed. When the killer is known, both players must be visible to the spectator. Existing explicit choices are preserved.

## 1.0.18

Use with tvtLobby 1.0.47. This release keeps protocol 3.

- In **Map → Vertical limits**, set a floor and ceiling for an objective zone or battlefield boundary. Choose heights relative to the zone origin or above sea level. Apply the changes and select the zone in World Editor to preview it.
- In **Mission End**, require a minimum number of objectives to be true at the same time. The shared timer keeps running while the minimum is met, even if the individual objectives change.
- Use current zone presence to check a zone formula independently of its owner or capture timer.

## 1.0.17

Use with tvtLobby 1.0.46. This release keeps protocol 3.

- Set a mission's maximum view distance in **Notifications & HUD → View distance**. The default is 3,500 m and the range is 500 to 10,000 m.
- Lower personal and server limits still apply. With an older Workbench integration the field is disabled.

## 1.0.16

Use with tvtLobby 1.0.44 or 1.0.43. This release keeps protocol 3.

- Export project saves the current mission and world, then creates a ZIP for the website with all saved scenarios and their resources.
- File Explorer selects the new ZIP in Documents → tvtLobby Exports. Earlier exports stay in place.
- The editor checks project structure and website size limits before finishing the ZIP. Uploading is a separate step.

## 1.0.15

Use with tvtLobby 1.0.43. This release keeps protocol 3.

- New missions default to showing the killer, victims, weapons, distances and kill count immediately after death.
- Freeze zone settings now explain where the warning starts and when crossing the boundary returns a player to the start.

## 1.0.14

Use with tvtLobby 1.0.41. This release keeps protocol 3.

- Select a named world entity as a map icon source and enable Follow to track it.
- Set Frontline line thickness, offset and separate colors for attack and defense.
- Preview the Frontline boundary using its full width and depth.

## 1.0.13

Use with tvtLobby 1.0.36. This release keeps protocol 3.

- New missions default to no result announcement before debriefing.
- All members can open the inventories of bots in their group during freeze by default.
- The freeze settings show how far players can move beyond a custom contour before they die.

## 1.0.12

Use with tvtLobby 1.0.33. This release keeps protocol 3.

- Set up Dynamic Mission objectives and deployments on the map. Validate positions and preview alternative layouts before saving.
- Draw circular objectives, freeze zones, map areas and battlefield boundaries. Set the radius in metres or drag the edge.
- Show or hide settlement names on vanilla and modded maps.
- Enable spectator targets through obstacles by default for new missions.

## 1.0.11

- Add a Mods page with resource scanning, loaded-addon selection, folder import and clipboard import/export in the game's mod-list format.
- Publish mission settings for Creating when saving a mission.
- Configure spectator map visibility for nobody, the spectator's faction or their group.
- Enable spectator overhead markers by default, with a personal toggle within mission permissions.

Use with **tvtLobby 1.0.11**. Update the addon, restart Workbench and replace the editor folder with the 1.0.11 ZIP when prompted. Later gameplay-only addon updates can keep using this package.

## 1.0.10

- Load buildings, roads and other map details from packed Workshop terrains.
- Fix map loading with mixed numeric and boolean mission fields.
- Add battlefield cleanup controls in Advanced settings.
- Place random-start points directly on the map, then assign groups, vehicles, factions, objects or combinations in the sidebar.
- Store start points as prefabs in a separate world layer; moving them changes the destination, and deleting the last allowed point restores authored starts.
- Keep factions in their authored formation and automatically move linked vehicles with their groups.
- Choose independent selection or distribution without repeats for the whole mission, preview the result and apply all edits together.

Use with **tvtLobby 1.0.10**. Update the addon, restart Workbench and replace the editor folder with the 1.0.10 ZIP when prompted. Missions and drafts are kept separately.

## 1.0.9

- Check the loaded addon identity when connecting, before opening mission data.
- Show the running editor version in the window title.
- Include the loaded integration version and addon location in compatibility messages.

Use with **tvtLobby 1.0.9**. Update both for this release, restart Workbench, then replace the editor folder using **Delete old version** and the new ZIP. Later gameplay-only addon updates can keep using this package.

## 1.0.7

- Prepare all briefing sections before applying them together.
- Apply group sorting and vehicle assignments together with one Apply.
- Assign vehicles by dragging between groups and vehicles in the Assignments tab.
- Configure friendly nametag distance, with a default of 3 metres.

Requires **tvtLobby 1.0.8**. The published Workshop addon 1.0.7 still uses the earlier editor compatibility contract. Restart Workbench after updating the addon. If prompted, close Mission Editor, use **Delete old version**, and extract the new ZIP into the install folder.

## 1.0.5

- Initial standalone Mission Editor package for Workshop users.

Compatible with Workshop **tvtLobby 1.0.5–1.0.7**; newer authoring features require the updated addon and editor.
