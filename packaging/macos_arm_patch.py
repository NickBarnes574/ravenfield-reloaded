# Patches BepInEx's macOS run_bepinex.sh so it also works on Apple Silicon:
# the doorstop library is x86_64 only, so the game is started under Rosetta, and
# DYLD_* variables are passed through `arch -e` (macOS strips them from /usr/bin/arch).
import sys
p = sys.argv[1]
s = open(p).read()
old = 'exec "$executable_path" $rest_args'
assert s.count(old) == 1, "unexpected run_bepinex.sh"
new = '''export DYLD_INSERT_LIBRARIES="${doorstop_directory}${doorstop_name}"
if [ "$(uname -m)" = "arm64" ]; then
    # shellcheck disable=SC2086
    exec arch -x86_64 -e DYLD_INSERT_LIBRARIES="$DYLD_INSERT_LIBRARIES" -e DYLD_LIBRARY_PATH="$DYLD_LIBRARY_PATH" "$executable_path" $rest_args
fi
# shellcheck disable=SC2086
exec "$executable_path" $rest_args'''
s = s.replace(old, new)
open(p, 'w').write(s)
