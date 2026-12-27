# dist: test builds for the updater

This branch holds the latest **test build** of Ravenfield: Reloaded (Windows and Linux zips) and the co-op RavenM fork (RavenM.dll, also inside the Windows zip),
with `latest/manifest.json` listing each file's SHA-256. It is not a release channel yet (Milestone 04 decides that).

Windows: follow the [install guide](https://github.com/NickBarnes574/ravenfield-reloaded/blob/main/docs/INSTALL_WINDOWS.md).

Install or update (Linux, native Steam build or the Windows build under Proton, game closed):

    curl -fsSLO https://raw.githubusercontent.com/NickBarnes574/ravenfield-reloaded/dist/reloaded-update.sh
    sh reloaded-update.sh            # Proton: also installs winhttp.dll + SDL2.dll; launch option WINEDLLOVERRIDES="winhttp=n,b" %command%
    # or: sh reloaded-update.sh --check   /   sh reloaded-update.sh --no-coop   /   sh reloaded-update.sh /path/to/Ravenfield

Sources: Reloaded https://github.com/NickBarnes574/ravenfield-reloaded (MIT), co-op https://github.com/NickBarnes574/ravenfield-coop (MIT, fork of RavenM CE).
