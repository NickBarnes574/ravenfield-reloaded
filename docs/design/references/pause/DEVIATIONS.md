# Pause and Settings (v0.53): deviations from the spec

| Item | Classification | Note |
|---|---|---|
| Pause sidebar width 560 px | Technically necessary | Fits the longest pause label at ItemTitle plus its icon; no width token exists. |
| Settings section headers 52 px (rows 60) | Intentional | Headers sit slightly shorter than rows to read as group labels. |
| Settings description padding 26 px | Outstanding | Move to CardPadding with the remaining panel paddings. |
| Reticle preview sky/ground colors | Technically necessary | Scene preview, not UI chrome (color ceiling 2). |
| Accent underline on the current tab / category bar | Intentional | Same as Kit tabs (navigation indicator), accepted in v0.45 screenshots. |
| No reference screenshot yet | Outstanding | Capture after Nick's in-game check. |

| Pause canvas scales with the screen height (1080 reference), 0.85.20.66 | Technically necessary | The game draws it at a constant pixel size: 1.5 times too large at 1280x720, buttons over the footer prompts. |
| Entries shrink from 60 to at least 48 px when the list would reach the footer | Technically necessary | Spec Ops plus sandbox has the most entries. |
| Section note in sentence case, regular weight, ellipsis inside the sidebar | Intentional | In capitals it ran past the sidebar's edge. |
