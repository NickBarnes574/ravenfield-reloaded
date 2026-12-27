# Install Ravenfield: Reloaded on Windows

This takes about five minutes. You only need Ravenfield on Steam. Everything else, co-op included, is in one zip.

## 1. Get the game ready

1. In Steam, install Ravenfield and let it finish updating.
2. Start it once, wait for the main menu, and quit.

If you have used BepInEx mods or RavenM in Ravenfield before, delete the `BepInEx` folder from the game folder first. Two copies of RavenM don't work together.

## 2. Download Reloaded

**[Download RavenfieldReloaded-windows.zip](https://raw.githubusercontent.com/NickBarnes574/ravenfield-reloaded/dist/latest/RavenfieldReloaded-windows.zip)**

## 3. Put it in the game folder

1. In Steam, right-click **Ravenfield** and choose **Manage > Browse local files**. A folder opens with `ravenfield.exe` in it.
2. Open the zip, select everything inside it, and copy it into that folder. If Windows asks, choose **Replace the files in the destination**.
3. Check that it looks like this, with `winhttp.dll` right next to `ravenfield.exe`:

```
Ravenfield
├── BepInEx
│   ├── core
│   ├── patchers
│   └── plugins
├── ravenfield_Data
├── doorstop_config.ini
├── INSTALL-RavenfieldReloaded.txt
├── ravenfield.exe
└── winhttp.dll
```

If you see a new folder called `RavenfieldReloaded-windows` instead, move what is inside it up into the Ravenfield folder.

## 4. Playing with a controller?

In Steam, right-click Ravenfield, then **Properties > Controller > Disable Steam Input**. Reloaded reads the controller itself, and with
both on, buttons act twice. Skip this step for mouse and keyboard.

## 5. Start the game

Start Ravenfield from Steam as usual. The first start can take longer. It worked if you see the **Ravenfield: Reloaded** picture and then
a new main menu.

Your version number is under **Settings > Support & Troubleshooting**. For co-op, both players must have the same one.

## Play co-op

Both players install the same version, and must be friends on Steam. Then follow the steps under [Co-op](../README.md#co-op).

## Update

Quit the game, download the zip again, and copy it over the old files, as in step 3. Your settings are kept.

## Remove it

Delete `winhttp.dll` from the Ravenfield folder to turn Reloaded off. To remove it completely, also delete the `BepInEx` folder and
`doorstop_config.ini`. That deletes your Reloaded settings too, but not your Ravenfield ones.

## If something goes wrong

| Problem | Try this |
|---|---|
| The old Ravenfield menu appears | `winhttp.dll` isn't next to `ravenfield.exe`. Do step 3 again. |
| `winhttp.dll` keeps disappearing | Your antivirus may have removed it. It is the loader from [BepInEx](https://github.com/BepInEx/BepInEx/releases/tag/v5.4.23.3), which some antivirus programs flag by mistake. Restore it and allow it if you're comfortable with that. |
| The controller does nothing | Plug it in, check step 4, and restart the game. |
| Buttons act twice | Steam Input is still on. See step 4. |
| Co-op says "Incompatible" | Both players download the zip again and copy it over the old files. |
| The game crashes or something looks broken | Send `BepInEx\LogOutput.log` from the game folder. It is replaced at every start, so copy it before you start the game again. |

Reloaded's Windows version has been played a lot through Proton on Linux, which runs the same files. It hasn't been tried much on a real
Windows computer yet, so please report anything odd.
