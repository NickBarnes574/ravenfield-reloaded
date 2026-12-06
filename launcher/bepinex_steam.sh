#!/bin/sh
# BepInEx launcher for native Linux Ravenfield under Steam (works with the
# Steam Linux Runtime container). Steam launch option:
#   sh ./bepinex_steam.sh %command%
# The outer pass swaps the game path in Steam's command for "/bin/sh <this> --inner <game>",
# so the doorstop environment is set inside the runtime container, right before the game starts.
DIR="$(cd "$(dirname "$0")" && pwd -P)"
SELF="$DIR/bepinex_steam.sh"

if [ "$1" = "--inner" ]; then
    shift
    export DOORSTOP_ENABLED=1
    export DOORSTOP_TARGET_ASSEMBLY="$DIR/BepInEx/core/BepInEx.Preloader.dll"
    export DOORSTOP_IGNORE_DISABLED_ENV=0
    export DOORSTOP_MONO_DLL_SEARCH_PATH_OVERRIDE=""
    export DOORSTOP_MONO_DEBUG_ENABLED=0
    export DOORSTOP_MONO_DEBUG_ADDRESS="127.0.0.1:10000"
    export DOORSTOP_MONO_DEBUG_SUSPEND=0
    export LD_LIBRARY_PATH="$DIR${LD_LIBRARY_PATH:+:$LD_LIBRARY_PATH}"
    export LD_PRELOAD="$DIR/libdoorstop.so${LD_PRELOAD:+:$LD_PRELOAD}"
    exec "$@"
fi

if [ $# -eq 0 ]; then
    # Launched by hand from a terminal: run the game directly.
    set -- "$DIR/ravenfield.x86_64"
fi

count=$#
found=0
for arg in "$@"; do
    case "$arg" in
        */ravenfield.x86_64|ravenfield.x86_64)
            if [ $found -eq 0 ]; then
                set -- "$@" /bin/sh "$SELF" --inner "$arg"
                found=1
            else
                set -- "$@" "$arg"
            fi
            ;;
        *) set -- "$@" "$arg" ;;
    esac
done
shift $count
exec "$@"
