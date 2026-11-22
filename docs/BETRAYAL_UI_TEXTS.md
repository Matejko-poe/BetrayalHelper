# Betrayal choice window: texts read from the UI (2026-11-20)

Read live through the bridge from `SyndicatePanel.EventElement` (type `BetrayalEventData`). Children are addressed by index; indices can differ per action, so the plugin collects all visible texts instead (`uiTexts` in `history/decisions.jsonl`).

Example: `Action.Id = Execute`, `CurrentEncounterJob = Intervention`, member Elreon (Sergeant).

| Element | Text |
|---|---|
| `E.4.4` | member name: `Elreon` |
| `E.4.6.0` | rank and division: `Sergeant\nIntervention` |
| `E.5.0.2` | flavour line of the encounter (hidden): `I'm no traitor or trader. I choose to die for the cause.` |
| `E.6.0` | button label `release` (no description text found under this button) |
| `E.7.0.0` / `E.7.1` | button `interrogate` / description `Elreon imprisoned for 3 turns. +2 Intervention Intelligence per turn. -1 rank on release` |
| `E.8.0.0` / `E.8.1` | button `execute` / description `+1 rank to Elreon` |

Also found: `SyndicatePanel.3.0.0` (hidden help text): "Interrogate syndicate members to gain intelligence about their division's Safehouse. When a bar hits 100%, raid that Safehouse!"

Findings:
- The prisoner counter is not a text element inside the panel: no `x/3` text exists under `SyndicatePanel` (searched 4 levels). Prisoners must come from memory (`state+0x94`), as the plugin does.
- Prisoner cards show "N TURNS LEFT" under them in the game.

## State vector offset moved (2026-11-20)

`SyndicatePanel + 0x3F8` read as an invalid vector (entries = 23 billion). The valid vector is at `SyndicatePanel + 0x400` (14 entries, names resolve: Hillock, Janus, Vagan, ItThatFled, Gravicius, Elreon, Riker, Rin, Guff, Haku, Jorgin, Leo, Korell, Aisling). `+0x220` also looks like a vector but its names do not resolve (garbage).

With the old offset the prisoner read returned an empty list, so the plugin saw 0 prisoners and could recommend Interrogate with a full prison. The plugin now corrects the offset itself (`AutoHealStateVectorOffset`, System tab "Deep check" shows the same scan) and the default is `0x400`.

`state+0x94` was `3` for Gravicius and `4` for Riker while the game showed 2 prisoners. The old filter ignored values above 3, so Riker was not counted. The filter now accepts 1-10.
