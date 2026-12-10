# Changelog

## Unreleased

- Add complete configuration profiles with default creation, duplication, rename, save, switch and inactive-profile deletion. Switching saves outgoing edits and refreshes overlay templates, fonts, colors and custom rows without restarting the mod. Atomic `Profiles.json` storage restores the selected profile after restart and supports backup recovery; existing settings are imported as `Default`. Approved game JS patches remain global and are not authorized by profile switching.
- Add profile persistence regression checks to Windows CI. In-game rendering/switching acceptance is pending.
- Profile switching refreshes conditional game patches and overall scale, while retaining current in-memory game-script approvals instead of reloading stale disk approvals.
- Keep approved patch Tag writes valid across profile changes, restore the previous overlay when a switch fails, and allow UMM profile management with F7 after a loaded mod is disabled.

## v1.1.8-rc.1 — 2026-12-04

This is a prerelease. Automated build and regression checks passed, but in-game validation is still pending for static Chinese text after a font rescan, pseudo BPM redisplay, hidden built-in row sampling, and custom group layout. UMM uses numeric package version 1.1.8.0; the release tag and assembly informational version identify this as RC1. The stable update index remains unchanged.

### Features

- **Visual text animation graphs**: build and preview Trigger, Delay, Tween and Output graphs per custom text row. Named spans animate their TextMeshPro mesh without changing line layout.
- **Advanced local JS game patches**: separately opt into type-checked Harmony Prefix/Postfix scripts that can change primitive arguments and results or skip the original. Once successfully applied, the approved snapshot and switch are saved separately from editor drafts. Startup restores that snapshot; turning the feature off persists immediately.
- **Conditional templates and triggered animation**: `If` lazily renders the selected branch and `Pulse` plays once when its condition turns true. Dynamic built-in and custom rows refresh independently, including per-player judgement rows and composite BPM/attempt text.
- **Opt-in JavaScript tags**: the custom tag panel accepts bounded JavaScript expressions that can read built-in tags and return text, numbers, or booleans; JavaScript is disabled by default.

- **Editable progress gradients in imported templates**: Import Built-in writes the full progress palette into the template (e.g. `{ProgressDetailed(-1,true,0=FFFFFF|50=FFAA66|100=DFC1FF)}`). Edit Hex stops without losing detailed tile counts, checkpoint splits or per-player co-op segments. Existing templates without the palette argument continue to use the display settings.

- **Per-line wrapping, spacing, height and rotation**: each custom line now carries its own wrap width (0 = no wrapping, so a long level name stays on one line instead of being sliced at the previously hardcoded 456 units), TMP line spacing, character spacing, paragraph spacing, an auto-height mode (the rect now follows the text's preferred height instead of a fixed 30 px box, which is what made multi-line rows sit off their anchor) with an optional fixed height, and a Z rotation. All of them apply live, without rebuilding the text object, and stacked rows in the main column and in the BPM / judge / combo groups now advance by the row's own height rather than a fixed 35 px, so a wrapped or large-font row no longer runs into the next one

- **Stack slot is selectable per custom line**: the single stacked/free toggle became a fold with five placements - Free (own X/Y offset), Main, BPM, Judge and Combo. A stacked row is parented straight to the chosen group's RectTransform, so it follows that group's drag, offsets and animations for free, and it docks right under the last line of that group in 35 px steps (below the BPM text block's preferred height, below the judgement object's own row, below the combo value's bottom edge). Group rows are re-docked on every ~10 Hz refresh, so BPM line wrapping, the combo digit pop and co-op judge-row count changes keep them attached; the main-column flow layout skips them. Group visibility applies to its rows by design (turning BPM off also hides the rows docked under it). Changing a row's slot rebuilds it, and the choice is persisted (clamped to 0-3 when the config is hand-edited)

- **Custom text lines now default to free placement**: a new line is created as a free-coordinate row instead of a stacked one. Stacked rows are parented to the main container, and two independent paths switch that container off - `AnyStackedTextVisible` (no built-in stacked row enabled) and the outside-play press-back block - so one wrong reading there took whole rows off screen together with the container. Free rows hang directly under the canvas and cannot be affected by it; the per-row placement fold still switches a line either way, and existing lines keep the placement they were saved with (a line whose object is somehow missing from the config is now treated as free too, matching the new default)

- **Pitch tags**: `{Pitch}` returns the current playback pitch (map pitch × speed multiplier), `{EditorPitch}` the level's own pitch setting (1 = 100%) and `{SpeedPitch}` the speed-trial multiplier - matching the reference Overlayer's ADOFAI tags. All three keep updating outside play, so a level's pitch can be shown in menus and the editor too

- **Per-line font for custom text lines**: each custom line picks its own font from a fold-out list (follow-main + every scanned font, current choice marked); unset lines keep following the main slot exactly as before. Applied both when lines are built and on global font changes, and picking a font triggers the material-level refresh (fonts bind different materials, and the shadow/outline cache is keyed by font too)

- **Hide title option**: a toggle in Display > Behavior sets the game's own unused flag `GCS.d_dontShowTitles` every frame - `scrHUDText.Update` reads it and disables every title graphic natively, so the level/song title at level start disappears with zero patches (same mechanism as the reference Overlayer module; the flag is reset when the mod is disabled)

- **Windowed FPS / frame-time sampling in templates (ported from the reference Overlayer's FpsTracker)**: `{Fps(500)}` returns the average FPS over the last 500 ms and only recomputes when the window elapses - the refresh interval is the window itself, so the number updates once per window instead of flickering every frame; `{FrameTime(500,0.00)}` does the same for average frame time. Window is clamped to 1-10000 ms; bare `{Fps}` / `{FrameTime}` keep the previous per-frame semantics, and different windows in the same frame never truncate each other (each query binary-searches its own start in a 4096-sample frame-timestamp ring buffer)

- **Custom text lines are individually placeable and the UI follows the repo's fold conventions**: five drag handles (`Ct0`-`Ct4`) join the layout editor so each custom line can be dragged like any built-in element (offsets land on the line's X/Y fields); stacked lines now apply those offsets on top of their flow position both in-game and in outside-play mode, and the per-row X/Y fields are always visible. Fold-style expanders (effect tools / line colour / atMax) switched from toggle checkboxes to the repo's ▼/▷ arrow buttons, and the per-line alignment labels are Chinese (左上…右下)

- **Dedicated gradient / animation / easing panels** (matching the reference's per-effect settings): the effect-tools fold now opens three tabs - Gradient (tag + range + from/to colours with live swatches, a 10-swatch quick palette, optional atMax colour, an easing picker with all 31 curves, and a live gradient bar preview), Animation (MovingMan start/end/hold/speed + invert + easing with a live evaluated preview) and Easing (EasedValue digits/speed + easing with a live preview); every tab inserts the finished tag expression to the clipboard. Also fixes `FxNum` returning its fallback on frames where the text was unchanged - after typing a number, the preview and the inserted expression used the default value instead of the typed one

- **Per-judgement combos** (ported from the standalone Overlayer): `{MarginCombo(XP|A)}` and `{MarginMaxCombo(XP|A)}` count the current tail / longest run restricted to a chosen set of judgements - the argument accepts the reference's short aliases (`XP` `PM` `PP` `EP` `LP` `TE` `TL` `VE` `VL` `A` `FM` `FO` `MP` `OP` `MS`) or full names, `|`-separated, and midspins are skipped exactly like the reference. Reads the ordered `hitMargins` list off the native margin tracker (reflected, cached by list identity + length), so a template can show things like "pure-perfect combo" or "no-early streak"
- **Co-op player context for templates**: when a template renders per player (the co-op judgement rows), tags whose `player` argument is omitted now resolve to that row's player instead of always player 0 - `{XPerfect}` in the judgement template shows each player's own count, and an explicit `{XPerfect(1)}` still overrides. Implemented as an evaluation context in the tag manager rather than per-tag plumbing, so every existing player tag benefits for free

### Performance

- **Strongly typed game-member reads**: `GameRefs` no longer boxes through `object` or pays a full reflected `GetValue`/`Invoke` on every access - the members are bound as strongly typed delegates (`FieldRefAccess` for fields, `CreateDelegate` for properties), which matters most for `paused` (read every frame) and `currentSeqID` (read on every hit). The declared member type is verified at bind time and a mismatch falls back to the reflected getter, so a wrong assumption degrades loudly in the log instead of silently returning `default` and leaving the overlay with frozen values

### Bug Fixes

- **Text animations survive tag-definition changes**: rebuilding runtime tracks after editing custom tags also restarts OnBind tracks instead of leaving them permanently stopped.
- **Settings backup recovery accepts a damaged JSON root**: a JSON `null` root now follows the same `.bak` recovery path as malformed settings instead of silently discarding the backup.
- **Font resource ownership and rescans**: release generated fonts and their resources without destroying borrowed game fonts. Keep the CJK fallback and its atlas alive across rescans so existing Chinese text can still render; release them on unload. Exclude the embedded source and pending-destruction sources from font discovery, and do not bake glyphs into a borrowed default fallback.
- **Local patch-script budget starts at script execution**: host API binding no longer consumes the script's time/allocation allowance. The execution, statement, API-call and memory limits remain unchanged.

- **JS tag native expansion guards**: joins, padding, string/raw concatenation, replacements and JSON now use bounded buffers or reserve space before native expansion. Deferred string coercion and JSON property snapshots reserve before materialization, and implicit `match`/`search`/`matchAll` patterns validate before construction. Regex work is restricted to the documented bounded subset; single-letter named captures remain supported. Added source-linked allocation/ordering/compatibility regressions and a built-main-DLL allocation check in CI. Unity/Mono game acceptance remains separate from .NET-host results.

- **Checkpoint-resume XAccuracy**: rebuild the displayed native XAccuracy from the restored hit-margin counts and the game's own weight table, so a Continue save cannot display Infinity or converge over later hits because a derived hit counter was not restored. The game's checkpoint penalty is retained outside the editor.

- **BPM rows recover inside cached pseudo-BPM intervals**: keep a numeric snapshot even while the block is hidden and repaint it when visibility/settings change. Ordinary live templates use the existing periodic refresh instead of rebuilding the composite text on every unchanged hit; animation and hit-triggered effects keep their cadence.
- **Grouped custom rows follow the same layout rules as the main stack**: disabled, empty and outside-play-hidden rows no longer reserve group space, and fixed-height rows use their configured height for spacing.
- **FPS templates respect the FPS refresh interval**: the generic 10 Hz template tick no longer repaints an ordinary built-in FPS row ahead of its configured timer. Animated templates retain per-frame updates; custom FPS rows keep their independent cadence and optional sampling window.
- **Tags keep collecting data with built-in rows hidden**: combo producers remain registered in both API paths, timing samples no longer depend on either timing display, and FPS tags read the independent frame sampler. BPM caches are published before template evaluation and stay current while the BPM block is hidden.
- **Ordinary tags refresh in event-driven rows**: built-in values such as FPS and song time now participate in the periodic template refresh, including through custom-tag wrappers. Only animation dependencies request per-frame updates.
- **Dynamic judgement templates keep their base colour**: periodic refresh preserves the row's purple base colour and player context instead of switching it to white.
- **Multiline main-stack custom rows reflow after evaluation**: initial and conditional height changes move following rows without replaying game-statistics updates. Fixed-height rows use their configured height, and outside-play rows keep their separate origin.
- **Effect-tool top colours use the correct argument slot**: selecting both easing and an at-max colour no longer generates a ninth, ignored ColorRange argument.
- **MaxPossibleCombo extends the current streak**: a previously broken peak is no longer added to the remaining tile count. Remaining midspins do not grow the projection, and automatic floors follow the auto-combo setting; the optional newer automatic-floor flag is read compatibly.

- **Mixed Chinese glyph sizes in dynamic overlay text**: characters added to the mod’s CJK fallback at runtime now receive the same ink-height calibration as the startup glyphs. Rescans and aliases do not scale a glyph twice; the game’s own fallback is left unchanged.

- **Nested animated template effects refreshed too slowly**: live-refresh dependency scanning now follows the tag expression passed into `ColorRange`, so `ColorRange(EasedValue(...), ...)` keeps its per-frame animation cadence.

- **Duplicate text-animation output application**: a Tween can no longer feed multiple Output nodes in one trigger track, preventing the same mesh transform from being applied twice.

- **Per-player effect state**: `EasedValue` and `MovingMan` keep separate animation state per player, and the state is cleared when a new run starts. `MovingMan` now rests at its configured default on first display and starts its pulse only after a real value change.
- **Hidden custom rows reset template nodes**: hiding a custom row now clears its `Pulse`/conditional surface state as well as its text-animation binding, so re-showing it does not inherit a stale trigger observation.
- **Non-finite template values are rejected**: `NaN`/`Infinity` arguments and effect source values no longer reach TMP layout or colour code; invalid arguments fail closed before rendering.
- **Malformed custom-line JSON is normalized**: non-finite offsets, widths, spacing, heights and rotations fall back to safe defaults, and null custom-text/custom-tag lists are restored to empty lists.
- **Imported timing-window templates respect XPerfect availability**: the XPerfect row is rendered only when `{XPerfectMs}` is positive, so r148 without the external integration no longer imports a `±0ms` row.
- **Animation graph layout recovery is bounded**: an occupied canvas at the coordinate cap no longer turns the node-placement recovery into an infinite loop.
- **Colour and lifecycle refresh**: BPM and Timing/HitOffset colour changes invalidate the relevant cached values, disabled/transitioning overlays reset tag gating and hide-title writes, and custom row style updates no longer rebuild TMP unconditionally.

- **Custom progress could stall with built-in rows hidden**: floor changes keep the progress cache current even when no built-in row uses it. Imported progress, accuracy, X-accuracy and XScore templates now use the live separator for both the first segment and subsequent co-op segments.

- **Importing built-in rendering collapsed co-op rows to player 0 and ignored detailed progress**: the generated Progress / Accuracy / X-Accuracy / XScore templates now render all co-op players with a single separator between segments and keep the built-in gradients and full-score gold in solo play. Progress uses the same seeded checkpoint value as the progress bar and follows Detailed Progress in solo play. Precision overrides round the original value once. `{AccuracyRun(0,4)}` selects player 0 in co-op and rounds to four decimals; omitting the player index includes everyone.

- **Importing built-in rendering dropped the potential value**: imported Accuracy / X-Accuracy / XScore rows now follow the live potential display mode, including standalone potential rows and inline current/potential values. XScore uses the built-in format, including a plain potential value in MAX-minus mode and no `(MAX-0)` at full score.

- **Level-name / CJK custom rows lost their per-line text effect until the font list was expanded**: writing freshly evaluated text containing CJK glyphs makes TMP rebuild its font atlas and swap the text's fontSharedMaterial back to the font's default material, so a row configured with its own shadow/outline rendered with the global effect instead (visibly wrong blur/weight on the level name). The ~10 Hz custom-text refresh now calls ShadowManager.EnsureMaterial, which detects the material swap by reference and rebuilds that one cached effect material from the current font material - the same thing expanding the font list did via ClearCache + ApplyFontToAll, but automatic. The material cache also records the source font material it was built from and rejects stale entries

- **Custom text styles showed one state after restart and another after touching settings**: on startup `Show()` ran `ApplyFontToAll()` before `MaybeRebuildCustomTexts()`, so its per-line loop over the still-empty `CustomTexts` list was a no-op, and `Show()` never called `ApplyAlignment` / `ApplyFontStyle` / `ApplyPositionOffsets` at all - the settings window did all three via `RefreshVisibility`. Same on-disk config therefore rendered with initial/default styles until any settings edit re-applied everything. Startup now rebuilds first and then runs the same full style-application pass the settings path uses

- **Custom-line outline / shadow switches did nothing**: the per-line effect panel called `DrawEffectControls` but discarded its `changed` return value. The global and per-slot panels feed that flag into a shadow-material cache clear plus a font reapply, but the custom-line panel only re-evaluated the template text, so the TMP outline material was never rebuilt and the setting looked inert. The return value is now folded into the same look-changed path

- **Official levels (2-X etc.) lost all overlay text during gameplay**: the new build's official levels don't run in the scnGame/scnEditor scenes, and the outside-play gate had just been switched to scene identity (IsScnGame / editor playMode) to fix the editor edit screen - so in 2-X the gate read "not in a level", outside-play mode activated mid-level and hid every built-in text and the progress bar (confirmed by the per-frame state log: inLevel=False IsScnGame=False editorInst=False inside the level). The gate is back to the level-loaded check (IsGameReady), with the editor exception preserved: when an editor instance exists the gate still uses playMode, so the editor edit-screen fix does not regress

- **Imported built-in templates showed the checkpoint line as raw text**: the generator wrote `{CheckpointsPassed}` while the registered tag is `CheckpointPassed`, so the one-click import filled the checkpoint slot with a name the engine cannot resolve (unknown tags stay verbatim on screen)

- **Margin-combo snapshots are cleared on every level restart**: the `hitMargins` cache keys on list identity + count, and checkpoint loads / `RevertToLastCheckpoint` mutate the same list in place. The known game paths keep count and content in lockstep (append, tail-pop, checkpoint-prefix replay), so this is defensive hardening against in-place mutations static analysis cannot see (other mods' patches, future versions) rather than a reproducible fix

- **Outside-play stacked lines went dark when the settings window refreshed visibility**: `RefreshVisibility` turns the main container off once no built-in stacked text is enabled, and the outside-play press-back block restored the TMP texts and the progress bar but not the container - with every built-in row disabled, any settings-triggered refresh (a toggle, a slider, closing the layout editor) also dimmed the stacked custom lines until the next level. The block now re-activates the container only when outside-play stacked lines exist

- **Settings window rendered as a giant blank grey panel**: an orphan `GUILayout.EndHorizontal()` in the text-templates section threw NRE on every layout frame once that fold was expanded; UMM's tab handler logs the exception once, deselects the mod tab (`ShowModSettings = -1`) and aborts the whole IMGUI pass via `GUIUtility.ExitGUI()`, so the settings area stayed empty until restart. The stray End is removed (Begin/End pairs audited: 73/73 horizontal, 8/8 vertical, 1/1 scrollview) and `Main`'s OnGUI wrapper now catches any future exception itself - rate-limited full-stack logging instead of letting it escape to UMM

- **`{MovingMan(...)}` `speed` argument is now optional** (default 250 ms) - `{MovingMan(Combo,140,108,108)}` no longer falls back to raw text as "missing required 4/5"

- **Progress bar disappeared for the whole level after entering from the menu/results**: `ExitOutsidePlayMode` (frame-driven from `OnUpdate`) can flip the mode flag off before the level's `Show()` runs, which skips Show's own restore block - and Exit never re-activated the progress bar that Enter had hidden, so every menu-to-level transition started with the bar inactive until the next settings change. Exit now restores it per `ShowProgressBar`

- **Outside-play custom lines went dark for good after any scene transition**: every `Hide()` (scene unload, wipe-to-black, editor ResetScene, loading scene) turns the canvas off, but the outside-play flag stayed set, so the per-frame driver never re-ran its enter path and the overlay stayed invisible until the next level - looking like the per-line "show outside play" toggle did nothing. The driver now detects the externally-darkened canvas and re-applies the full enter routine

- **"Show outside play" lines never appeared inside the editor**: the outside-play driver treated "not in a level" as `!IsGameReady`, but the editor keeps controller/conductor alive with `isGameWorld = true` (the scnEditor scene ships no conductor - the runtime prefab defaults to true and nothing clears it), so `IsGameReady` stayed true across the whole editor and the mode never activated on the edit screen. The gate now matches the reference `IsPlaying` semantics: a play session is the scnGame scene or the editor's play mode (`scnEditor.playMode`, pause-in-play included); the editor edit screen and menus count as outside play. The per-frame canvas ruling (`Canvas.enabled = !paused`) now exempts outside-play mode too, otherwise the paused editor controller kept the canvas off

- **Stacked custom lines drifted when the settings window opened**: `SetupLocation` derives the stack flow height from game-state-dependent conditions (checkpoints / no-fail / start tile), and the outside-play enter path never re-ran it - so lines sat at their in-game stack slots in menus and only re-flowed (to a different y) once opening the settings triggered a `RefreshVisibility`. Outside-play mode now flows stacked lines from a fixed top anchor, gated per-line by "show outside play", completely independent of game state, and the enter path re-runs the layout immediately. `Settings.OnGUI` also resets `GUI.changed` on entry so UMM's own controls in the same IMGUI pass can no longer trigger per-frame `RefreshVisibility` while the window is open

- **EasedValue restarted from the original value on every jump**: the ported animation state pushed the new target before sampling the current interpolated position, so after two consecutive value changes the number glided from the very first value instead of continuing mid-flight. The state transition now matches the reference - sample the current position, then commit it as the new origin and restart the timer

- **Effects tags** (ported from the standalone Overlayer): `{ColorRange(tag,min,max,fromHex,toHex,ease?,maxLength?)}` reads any other tag and returns a hex colour interpolated between two stops - `<color=#{ColorRange(Progress,0,100,FF0000,00FF00)}>{Progress:0.0}%</color>` gives a progress gradient without touching the colour settings; `{EasedValue(tag,digits?,speed?,ease?)}` makes a number glide to its new value instead of snapping; `{MovingMan(tag,start,end,def,speed,invert?,ease?)}` produces a pulse between two sizes when the referenced value changes. All 31 easing curves from the reference (elastic, bounce, back, expo, ...) are included, the tag argument is a full tag expression (`Progress`, `Accuracy(1)`, `XScore:0`) parsed once and cached, and an optional 8th `atMax` argument returns a dedicated colour once the value reaches max. The invocation core has been rebuilt to match the reference engine: quote-aware/paren-depth-aware argument splitting, lenient extra-argument handling (extras are ignored instead of failing the whole line), a bare tag missing required arguments renders its raw text instead of an empty shell, arguments coerced through a full converter (enums, nullables, culture-fixed numbers) once per evaluation, and each tag compiled once into an expression delegate (no per-frame reflection Invoke) - that is how the gold "perfect" tint of XAccuracy/XScore is reproduced in templates (the import fills them via the new `{XScoreRatio}` tag, XScore / judged-max x100). Templates containing animation tags are now evaluated every frame (custom lines and the combo value) instead of once per change, so the animations actually animate - e.g. a combo bounce: `<size={MovingMan(Combo,140,108,108,300)}>{Combo}</size>`. Tag count is now 119 with built-ins. On top of built-ins, a `Custom tags` section lets you define your own composite tags without code: each entry maps a name (letters/digits/underscore) to a template snippet that may reference any tag - built-in or other custom ones (cycle-guarded) - and every template can then use `{Name}`; names colliding with built-ins are rejected with a log warning, and edits apply instantly
- **More game-value tags**: `{MaxXAccuracy}` / `{MaxXAccuracy01}` (the game's own `maxPossibleXAcc` with the native checkpoint penalty 0.9875^n - the same number the results screen derives), `{LastXScore}`, `{Difficulty}` (localized via `RDString`, falls back to the raw enum name) / `{DifficultyRaw}`, `{SessionAttempts}` (attempts started this game session, counted at every real run start) and `{FrameTime}` (average frame time in ms). Tag count is now 115

- **Playback-state gating for tags** (ported from the standalone Overlayer's `TagType.BlockOnNotPlaying` / `BlockOnPaused`): every game-value tag now freezes at its last good value instead of flashing `0` or garbage while a level is not loaded (menu, results, scene transitions) or the game is paused. The freeze uses the same rule as the reference - keep the previous evaluation, and only fall back to the raw placeholder if the tag has never evaluated - so a template line never blanks out mid-transition. A small set of tags is exempt and keeps updating everywhere: `{Fps}`, `{Title}`, `{Artist}`, `{Author}`, `{LevelName}`, the `{IsAuto}` / `{IsNoFail}` / `{IsPractice}` / `{IsPaused}` booleans and the `{PColor}` / `{Newline}` layout helpers. Game-state detection mirrors the reference module: playing = a level with floors is loaded (covers the editor too), paused = the game's own pause flag

- **User-defined text lines**: the overlay is no longer limited to its fixed readouts. A new `Custom Text Lines` section lets you add as many extra lines as you want, each one a template (`{Tag}` / `{Tag:0.00}` / `{Tag(1)}`), evaluated at about 10 Hz so live values like `{Fps}` and `{MusicTime}` keep moving without paying a reflection call on every frame. Each line picks its own placement - `Stack` flows it into the existing left column right after the built-in rows, `Free` gives it its own X/Y offset anywhere on screen - plus an optional font size (0 = follow the main stack); the lines inherit the main slot's font, alignment, style and shadow/outline effects. Rows are a real list: add and delete freely, disable without deleting, and everything persists in `Settings.json`. A `Show outside play` toggle keeps the custom lines visible in the menu / results / scene transitions too - the canvas lights up with ONLY the custom lines rendered (every built-in element stays hidden), and the built-in overlay returns unchanged the moment a level starts. Each row also gets its own look: an alignment picker (follow the main column or any of the nine TMP alignments), a font-style picker (follow / regular / bold / italic / bold-italic), an independent shadow-and-outline override that reuses the same editor controls as the per-slot text effects, and a built-in colour picker for the line's base colour (template parts not wrapped in `<color>` use it) - anything left on "follow" simply inherits the main slot. Objects are only rebuilt when the line count, placement mode or font size changes, so typing a template never destroys and recreates TextMeshPro objects

- **Tag-based text templates**: every overlay readout can now be rewritten as a free-form template instead of its fixed built-in line. A dedicated `Text Templates` section (its own fold, separate from the custom-label editing) gives each readout - progress, accuracy, XAccuracy, XScore plus the three potential variants, music/map time, checkpoint, best, tile/current BPM, KPS, attempt/full attempt, timing scale, judgement, combo value, judgement window, FPS, author, state, death, start, timing/average timing and hit offset - its own template field; a non-empty template replaces that whole line, an empty one keeps the previous rendering byte for byte. Templates run through a small engine that resolves `{Tag}`, `{Tag:0.00}` and `{Tag(1)}` placeholders (the number is the co-op player index, so a single line can compose several players), keeps an unknown tag verbatim so a typo is visible on screen instead of silently blanking the line, accepts `{{`/`}}` for literal braces and caches the parse per template string. 105 tags ship: progress/tile/checkpoint/best/start values, accuracy and its potential variants, the four XScore values in the same native-marginTracker accounting the built-in text uses, every judgement count (XPerfect, Perfect±, early/late perfect, very/too early or late, fail miss/overload, multipress, judged and scored tiles), formatted and raw music/map time, tile/current BPM and KPS, attempt counters, timing/average timing/hit offset/timing scale, FPS, author, state, the four judgement-window widths, plus `{PColor(n)}` and `{Newline}` for layout. A second pass ported the useful entries from the standalone Overlayer mod's ADOFAI tag module: judgement aggregates (`{Fast}` / `{Slow}` / `{InnerPerfect}` / `{OuterPerfect}` / `{VeryTotal}` / `{TooTotal}`), `{Auto}` / `{OverPress}` / `{Miss}` / `{Overload}` / `{PXP}`, `{MaxCombo}` and `{MaxPossibleCombo}`, peak-map `{MaxBpm}` / `{MaxKps}` plus the pitch-excluded BPM variants, split music/map time components (hour/minute/second/millisecond), `{Title}` / `{Artist}` / `{LevelName}`, the `{IsAuto}` / `{IsNoFail}` / `{IsPractice}` / `{IsPaused}` booleans and 0-1 ratio forms of progress/accuracy. Templates are stored in `labels.json` beside the labels. Players no longer have to guess what is available: the section carries an `Available Tags` browser that lists every tag by category with a one-line explanation each (localized English / 한국어 / 中文, following the settings language), clicking a name copies `{Name}` straight to the clipboard, a search box filters the list by tag name or description, `Copy Tag List` dumps every registered name at once, `Import Built-in` fills every template field with an equivalent of that slot's built-in rendering (labels, separators, decimal places and gradients from the current settings - gradient colours become `{ColorRange(...)}`), and `Reset Templates` returns everything to the built-in rendering by clearing the fields

- **Per-text label/value separators**: every overlay readout can now use its own separator between the label and the value. The custom-labels section grows a small input next to each label row, covering progress, accuracy, XAccuracy, XScore, music/map time, checkpoint, best, tile/current BPM, KPS, timing scale, FPS, author, state, death, start, timing and hit offset (plus the coop segments between players); XScore and the judgement-window rows get a separator-only entry since they have no editable label. The defaults keep the previous look - ` | ` everywhere except the timing scale and hit offset, which stay ` - ` - and an empty field removes the separator entirely. Separators are stored next to the labels in `labels.json`, applied live to every text, and missing fields in older configs fall back to the defaults
- **Per-section text effects**: shadow and outline can now be configured per overlay section instead of one global look for everything. Each font slot (main stack, BPM, judgement, combo title, combo value, timing scale, attempt) grows a `Custom Effects` toggle in the font panel; enabling it copies the current global settings as a starting point and then lets that section have its own shadow (offset, colour, softness) and outline (width, softness, colour), with a `Copy Global Settings` button to pull the global values back in. Sections without the toggle keep following the global settings, so existing setups look exactly the same after the update. The effect material cache is now keyed by font *and* effect parameters, so two sections sharing the same font can still render different shadows and outlines

- **Co-op XScore disagreed with the results screen by 2 points**: the `MAX-n` denominator was derived from the map maximum minus the remaining hit floors, and the remaining count was taken from the player's planet position, which lags one floor behind the shared controller progress at the moment of a hit. The last hit of a run therefore rendered as "one floor still to go" - `270 (MAX-18) (272)` instead of the native results' `270 (MAX-20)` - and the stale value survived to the results screen because no further hit arrives to correct it. The denominator is now the number of scoring floors already judged (counted from the hit data, so it is immune to the position lag) with the remaining floors only feeding the potential value, matching the native `DetailedResults` formula; the coop XScore heading no longer doubles the separator either
- **XScore perfect colour no longer changes with Apply To All**: XScore now uses the same fixed settings gold as every other perfect readout, and the global hue action no longer rewrites its hidden `PerfectColor`; the visible gradient stops still follow the chosen base hue
- **Forward combo title sat too low**: the non-reversed layout placed `ComboTitle` at a hard-coded `43.505`, which is half the value text height only at the reference's `fontSize` 78 — with the default `ComboValFontSize` 108 the title was ~17px short of the number's top edge and sank into the digits. The offset is now half the value text's actual height, derived from the live font size (measured once from the TMP preferred height, with the reference ratio as a fallback), so it tracks any `ComboValFontSize` and is re-applied when the font size setting changes; the bump animation also follows the growing font instead of a fixed `+15`. The reversed layout is untouched

## v1.1.7.1 — 2026.10.11

### Features

- **Hit offset next to the judgement line**: shows the latest hit's millisecond offset right above the judgement line, so the reading is visible in peripheral vision at the moment of the hit; independent of the existing `Timing` stack line (its own toggle, colour gradient, decimal places and custom-position offset), and it shares the same sample path so it works with `Timing` on or off (issue #6)
- **Layout editor (FreeMake-style)**: a drag-to-place editor for every custom-position element, following the interaction paradigm popularized by community key-viewer editors — click to select and drag on the real screen, a drag threshold so a click never nudges an element, alignment snapping to other elements and the screen edges/centers with guide lines (Alt temporarily disables snapping), arrow-key nudging (Shift = 10px), Ctrl+Z undo, and immediate persistence. Every coordinate is also a directly editable number field, so a value can be typed exactly (values clamp to the same range as the sliders; typing is buffered so intermediate states like `-` or `1.` survive, applies live without writing to disk on every keystroke, and persists when the field loses focus). It writes the existing per-element offset fields and the element layout still comes from the same code path, so nothing about rendering changes; the editor itself is an original IMGUI implementation

## v1.1.7 — 2026.10.10

### Features

- **Diagnostics panel**: settings can show the detected game API, loader, XPerfect source, font inventory and overlay state, and copy the report to the clipboard
- **Font rescan**: `CustomFonts` can be rescanned from the settings panel without restarting the game
- **Local data recovery**: settings, labels and colors now use atomic `.tmp` + replace writes with `.bak` backups; Plays.dat uses the same atomic replacement
- **MelonLoader settings UX**: the settings window stays reachable when `ModEnabled` is off, and both Save/Close paths persist edits
- **API verification hardening**: explicit `Libs` paths must contain `Assembly-CSharp.dll` (invalid paths now fail with exit code 2), and r150-only XScore/colour members are checked
- Failed enablement now backs off before retrying; checkpoint discovery distinguishes “not ready” from “no checkpoints”, and legacy display order is migrated only when the new field is absent
- **Results perfect breakdown**: before the results line is built the layout preset is temporarily forced to `Default`, so the game itself prints `稍快 / 完美 / 稍慢` as three columns on one line, and a compact `[+ / X / -]` breakdown is then appended to the center column (Auto folded into the X slot, same convention as the game's own `ResultWithAuto`); the preset is restored afterwards even if the original method throws; r149+ only, off by default, and inert on r148

### Performance

- Settings visibility is refreshed only when a control actually changes instead of on every IMGUI Layout event
- Map time, canvas state and optional time updates are throttled/cached; XPerfect probing is limited to 4 Hz when the external mod is installed but disabled
- Coop progress strings reuse their buffers, and the author lookup caches its reflected property

### Bug Fixes

- Display toggles now re-register their Harmony patches after a change; enabling BPM/judgement/accuracy/combo/progress in-game no longer leaves their updates frozen
- Checkpoint retries clear timing samples, show the current floor on re-enable, and settle pending attempt/best state before the overlay is destroyed
- Timing-window visibility, AvgTiming layout, Full-Attempt-only startup, cross-map XScore caching, and state/death refresh order are corrected
- Legacy display-order arrays, out-of-range numeric settings, invalid color stops and malformed play data are normalized defensively
- Death no longer freezes the music time as “played to the end”: an audio reset caused by death/retry is distinguished from a natural song end, and the last valid time stays until retry
- The advanced combo title returns to `Perfect` after a death/checkpoint retry; the deduplicated first-show path now applies only to the enable-time Show and never swallows a new run

## v1.1.6 — 2026.09.19

### Features

- **Timing display modes**: `Timing / AvgTiming / Both / BothInOneLine` — the average can now sit on its own stack line (`AvgTiming` element), and the per-text decimal slider (0-5) replaces the shared precision for the Timing text
- **XScore text** (r149+ only): the game's native XPerfect score (X=2, Perfect±=1) computed from `hitMarginsCount`, shown as a plain value, `x/max`, or `x (MAX-n)` — with a potential variant; `Midspin` hits are excluded from the judged-tile count, matching the game's scoring. Disabled on r148 where the game tracks no XScore
- **Potential values** for Accuracy / XAccuracy / XScore (math verified against the r150 `CalculatePercentAcc` source): "what the final value becomes if everything remaining is perfected". Accuracy potential reverse-engineers the game's effective denominator (the native formula lets acc exceed 100% — every Perfect adds +0.01%); XAccuracy potential mirrors the game's own `maxPossibleXAcc`. Modes: Current / Potential / Both / Both-in-one-line, with dedicated stack elements for the separate-line modes (single-player; coop renders inline per player)
- **Per-text decimal places**: Progress / Accuracy / XAccuracy / Best / Timing each get their own 0-4 (0-5 for Timing) slider in their settings section; the old global slider now only governs the extension texts (FPS, Start)
- **Timing auto-hit filtering**: autoplay, per-player auto and auto-floor hits no longer enter the timing statistics — on r149+ those hits carry the ideal timestamp (≈0 ms) and were dragging the average toward zero
- **Settings now declare what each text type means**: every mode selector got a distinct label (分数格式 / 潜力值显示 / 显示模式 — formerly four selectors all named「文本类型」), the cycle buttons show localized value names with meaning (仅当前值 / 仅潜力值 / 当前+潜力（两行）/ 当前 (潜力) 一行; 纯分数 / 分数 / 满分 / 分数 (MAX-n)…) instead of raw English enum names, and a dimmed one-line hint under each selector defines the concept — potential value, XScore scoring (X=2 / Perfect±=1, r149+ only), hit offset vs. average, and the coop inline merge — in all three languages

### Bug Fixes

- **XScore / 潜力值文本始终不显示**：`ExtendedDisplayOrder` 的字段初始值仍只到上一次新增元素为止（`10..15`），而 `Settings.Load` 只在数组为 null 或空时才回退到 `GetDefaultExtendedOverlayOrder()` —— 于是五个新元素（`AvgTiming`/`XScore`/`P.Accuracy`/`P.XAccuracy`/`P.XScore`）从未被布局遍历到，新装与老配置都中招。默认数组已补全，`Load` 还会把保存的顺序里缺失的默认元素追加到末尾，已有 `Settings.json` 也会被修好
- **只开 XScore 时整块不可见**：主容器 `SetActive` 与 `Show` 的布局门控漏了 `ShowXScore`，关掉进度、只留 XScore 会让整条栈隐藏；两处改用新增的 `Settings.AnyStackedTextVisible`
- **关掉精度/X精度后 XScore 不更新**：精度补丁（`ScrMistakesCalcAccPatch` / `ScrMarginCalcAccPatch`）与逐格补丁只按 `ShowAccuracy || ShowXAccuracy` 注册，两者都关时 XScore 冻结在初始空串；`ShowXScore` 现已并入这些注册门控
- **「仅潜力值」模式下主文本行残留（冻结旧值）**：`SetDualText` 在 Potential 模式只写 `P.*` 文本、永不写主文本，但 `IsExtendedElementEnabled` 的主元素门控不看 `*TextType` —— 主文本行继续占着栈位，且游戏中途从当前值切到仅潜力值后主文本永远停在切换前的旧值。主行现随模式隐藏（coop 例外：潜力值内联进主文本，主行恒显）
- **coop 潜力 X 精度分母错用 `seqID`**：`SetXAccuracy` 直接把 `seqID` 当已判定格数外推，未经 `GetJudgedTiles` 扣除 Midspin（r149+），含 Midspin 的图里潜力 X 精度有偏差；现与单人路径一致
- **XScore 满分途中显示 `MAX--2`（结算才恢复）**：游戏源码 `scrPlanet.cs` 里 `AddHit`（我们的更新在其内部的 `CalculatePercentAcc` 后缀触发，`hitMarginsCount` 已含本次）先于 `MoveToNextFloor` 更新 `currentSeqID`——打击瞬间 `seqID` 恒落后一格，`judged = seqID − midspin` 少算一格，满分会显示负的 MAX 差值，直到通关时序落定才变回 `MAX-0`。`GetJudgedTiles` 改为对 `hitMarginsCount` 求和（与 XScore 同一瞬间读取、天然自洽），不再依赖 `seqID`；检查点重试时游戏清零 `hitMarginsCount`（r150 2026-09-13 起在 `scnGame.Play` 里显式调用 `marginTracker.Reset()`），求和式随之归零，与原生 acc 重开同口径
- **XScore 的 MAX−n 与游戏结算完全同口径**：r150 结算界面公式为 `xScore (MAX-{maxXScore − xScore})`（`DetailedResults.cs:92`，普通局 num7=0）。现反射直读原生 `xScore`/`maxXScore`（公开成员，反射以过 compat-r148 编译门禁），实时显示为 `maxXScore − xScore − 2×剩余玩家打击格`——结算时剩余为 0、与游戏逐字相等；开局为 0；TooEarly 这类不前进格子的多余按压不影响分母（此前两版分母分别把 auto 地板算多、把多余按压算多，实测与结算差 +2 / +16）。潜力值 = 剩余玩家打击格全 XPerfect 的收敛值，目标是全图满分常量。另在 `MoveToNextFloor` 后缀补一次同帧刷新，消除 `currentSeqID` 滞后一格造成的瞬间毛刺
- **XScore 的 `(MAX-n)` 两处冗余省略**：n == 0（未掉分）时不再显示 `(MAX-0)`；潜力值的 MAX−n 恒等于当前值的（两者都 = maxXScore − xScore，潜力只是两边同加 2×剩余格），不再重复展示——一行双值从 `0 (MAX-0)(1022 (MAX-0))` 变为 `0 (1022)`

### Refactor

- **移除 AssetBundle 管线，默认字体改为内嵌自释放**：旧方案只有一个 698KB 的 OTF 字体和一个三个 Image 全部使用 Unity 内置 `UISprite` 的 prefab，却为此维护着一个 Unity 编辑器工程、三份 bundle 二进制（其中两份字节完全相同且 manifest 都写着 `UnityVersion: 6000.3.16f1`，双包拆分早已名存实亡）以及一份 4.29MB 的 bundle 死资产。现在：字体作为 `EmbeddedResource` 直接内嵌主 DLL（不经压缩，无需打包脚本、无 gitignored 构建输入、全新克隆零额外步骤），首次运行释放到 `ModPath\assets\`——仅写缺失文件，用户替换过的永不覆盖，`.tmp` + `Move` 原子落盘；进度条改为纯代码构建，逐字段对齐原 prefab（子物体顺序、锚点、pivot、尺寸、颜色、Sliced 类型）。整个 Unity 编辑器工程（63 个文件、约 44MB）与全部 bundle 产物删除，`BundleLoader` 由 `AssetLoader` 取代，CI 打包步骤与 README 同步精简
- **清理与防御**：`AssetBundles/`（无后缀）目录及其 4.29MB bundle 死资产运行时零引用，已一并清除；代码重建的进度条在取不到 Unity 内置 `UISprite` 时退化为直角矩形并记日志，不再静默出错（原 prefab 的 Sliced 类型与 11px 九宫格边框在 14px 高的元素上本就退化为直角，此处保持原观感不变）

## v1.1.5 — 2026.09.12

### Features

- **Judgement timing window display** (PR #5 by Wang125510, closes #4): four judgement tiers (optional XPerfect / Perfect / Great / Good) shown as ±milliseconds appended under the BPM block, computed through the game's own boundary function so the numbers match real judgement exactly (on r148+external XPerfect mod the X row follows the mod's `max(15° × marginScale, 16.67 ms)`; on r149+ it reads the native boundary, which after the r150 hotfix is `max(12.5° × marginScale, 16.67 ms)` and scales with pitch). Adds the `ShowTimingWindow` toggle, four customizable tier labels, and EN/KO/CN localization
- **One build for r148 and r150** (`GameCompat` / `HitMarginCompat`): every r150 breaking change is absorbed by runtime probing — the 12→16-value `HitMargin` enum is resolved by name (no compile-time constants anywhere), `GetAdjustedAngleBoundaryInDeg` is bound per actual signature, the removed `scrMisc.GetHitMargin` is replaced by version-selected `GetHitMarginInDeg`/`GetHitMarginInSec` patches, and `CalculatePercentAcc` picks its overload at runtime. The source compiles clean against both DLL sets; `VerifyGameApi` now checks signatures and version-disjoint groups instead of names only, and CI gained an r148-baseline gate job plus API verification on both
- **ExtendedOverlay master switch removed**: the six extra texts (FPS / Author / State / Death / Start / Timing) are now independent toggles sharing one stack and one order editor with the main texts; EL-perfect combo, orange combo, pseudo-BPM and hide-debug became standalone behavior toggles (orange combo now also works in the normal combo path); new explicit style toggles `DetailedProgress` (cur/total \[-remaining\]) and `TimeDecimals`; decimal precision defaults to 2 and applies to all texts. Legacy configs migrate once based on the presence of the old `ExtendedOverlayMode` key — ex-ExtendedOverlay users keep their look, ex-normal users keep theirs, and the migration never re-fires after the first save

### Bug Fixes

- **r150 silent data corruption**: judgement counts, death totals, pure-perfect checks and combo classification all used raw `HitMargin` indices that shift wholesale on r149+ (e.g. `h[3]` becomes PerfectMinus, Auto moves 10→12) — now resolved by name per running version
- **±Perfect display order**: the XPerfect breakdown printed `+ X −`, putting slightly-early counts in the right-hand slot; now `− X +`, matching the early-left/late-right convention of the whole line (and `HitMarginHelper` on r150)
- **Midspin keeps combo** on r149+: midspins no longer reset the combo or trigger the non-perfect title
- **XPerfect colour follows the game on r150** (`colourXPerfect`, white by default) instead of the external mod's blue `#4DCCFF`, which remains the r148 fallback
- **Timing data flow**: the hit-margin patches are now applied unconditionally with the `ShowTiming` gate inside `UpdateTiming` — previously the patch only mounted if a `RefreshPatches` happened after the toggle, leaving the Timing text frozen until some other switch was flipped; `_timings` also self-initializes
- **Settings migration is one-shot**: the legacy-ExtendedOverlay migration only runs while the old `ExtendedOverlayMode` key is still present in the JSON — a missing key no longer re-disables the user's toggles on every launch; the XML fallback also migrates before serializing (its results previously never reached disk)
- **Stack layout guard**: `Show()` now lays out the text stack when any stackable element is enabled — previously an Accuracy-only setup never positioned its texts

- **XPerfect probe hardening**: `EnsureInitialized` wraps the UMM probe in try/catch and permanently disables probing when the UnityModManager assembly is absent (pure MelonLoader installs), instead of throwing once per frame
- **MelonLoader `ModEnabled` preference honored**: startup no longer auto-enables the mod when the preference is off; a lightweight per-frame watcher enables/disables live as the preference changes
- **Best-record multiplier key**: `LastMultiplier` now uses song pitch only — planet speed (which drifts mid-level with BPM events) no longer splits one map's best records across multiple keys; attempt counting already used pitch-only
- **Repository.json update source**: the download URL now points at the actually published `JipperOverlayer-UMM.zip` release asset
- **Lazy patch poller busy-wait**: the 100 ms `Task.Delay` moved outside the scene-loading branch, so the background loop yields during scene loads instead of spinning
- **Time-text color NaN guards**: all six `time / totalTime` divisions (Overlay + ExtendedOverlayModule, music/map time) fall back to white when the total duration is unavailable
- **Custom labels apply instantly**: editing any of the 31 labels (including while paused) forces a full overlay text refresh via the new `Overlay.RefreshAllTexts` / `IOverlayTextManager.DirtyTextCaches` — previously Checkpoint/Best/BPM/TimingScale/Death/Author/Timing edits stayed stale until their underlying value next changed
- **Combo title state consistency**: `Show()` syncs the custom main label on fresh starts (checkpoint keeps keep the alt title as designed); label edits respect the ExtendedOverlay alt-title state via the new `IsAltComboTitle`
- **Language preset buttons refresh**: applying the EN/KO/CN presets now routes through the overlay refresh path
- **Out-of-range language clamp**: `Settings.Load` clamps a hand-edited `CurrentLanguage` back to EN/KO/CN instead of crashing every GUI draw

### Performance

- **Timing window per-frame cost**: `TimingWindowCalculator` memoizes its result keyed on every input the game function secretly reads (`GCS.difficulty` / `currentSpeedTrial` / `HITMARGIN_COUNTED`, plus bpm × speed, pitch, marginScale, XPerfect availability) — unchanged inputs skip the four game-function calls entirely; the ms-conversion lambda became a static method (no per-frame closure allocation); persistent failures warn once instead of every frame. The overlay throttle compares rounded whole milliseconds, so TMP re-meshes only when a displayed value actually changes
- **Settings GUI throttle**: `OnGUI` runs the full `RefreshVisibility` pass only during the Layout phase or after an actual edit, instead of on every IMGUI event
- **Coop text pooling**: per-player death/state rendering reuses a static `StringBuilder` instead of allocating per call
- **Slide inputs keep raw text**: slider text fields preserve intermediate input (cleared box, minus sign) instead of snapping back, matching the `PosSlide2` behavior

### Removed

- `ShadowManager.ApplyDarkShadow` — an exact duplicate of `ApplyShadow`; combo texts follow the global text-effect settings like every other slot

## v1.1.4 — 2026.08.12

### Features

- **Asynchronous lazy-loaded patches** (PatchManager): register patches with a `lazyTrigger` — applied asynchronously only when both the toggle and the trigger allow, without touching the update loop. A background poller applies/unapplies on demand, isolates permanently failing patches (`_failedPatches`) instead of retrying every tick, and is torn down safely on disable/quit (cc616d2)
- **PatchManager scene-awareness**: the lazy poller pauses while a scene loads and cancels on application quit; `Initialize` now resets every cache and the quitting flag so re-enabling starts clean (7a0d892)

### Performance

- **GameRefs centralized state access layer**: new static facade (`GameRefs`) exposes controller/conductor/level-maker/RDC/etc. through delegate calls instead of scattered reflection and direct type access; `PatchManager` gained `CreateMemberGetter` and friends with full delegate caching, so high-frequency reads cost a plain delegate call (b66d84b)
- **Pre-baked hex color LUT**: `ColorPerDictionary` bakes a 256-step RGB/RGBA hex lookup table (built through `ColorUtility`, byte-identical output) and the Progress / BPM / coop Accuracy hot paths now read it by index instead of interpolating a color and converting to hex per frame; the LUT invalidates itself on any color edit. The per-hit player nameplate hex in `VersionSafe` is memoized. All rich-text overlay colors now carry alpha (single-player Progress included, matching the color editor's alpha slider). Removed the unused `BpmCalculator.ColorToHex`
- **Dynamic glyph pre-baking**: the bounded overlay charset — ASCII printable, every character used by the three UI languages, and user-custom labels — is baked into all TMP dynamic font atlases at boot via `TMP_FontAsset.TryAddCharacters` (overload resolved at runtime across the string/`uint[]`/`IEnumerable<char>` signatures TMP versions use; multi-atlas enabled; static atlases skipped in silence). Removes main-thread atlas re-rack + texture-rebuild spikes on first render and on EN/KO/CN language switches. Glyphs a font can't produce (e.g. Hangul in a Latin-only ttf) simply stay unbaked and keep falling back to the CJK font
- **XPerfect probing gated**: when XPerfect is not installed the probe is disabled permanently (it can't be installed without a restart); when installed-but-disabled it keeps polling every frame (it may be enabled in-game); when active it stops after the first successful cache and recovers automatically via the toggle event when disabled again

### Bug Fixes

- **Level-name position no longer reset**: `ApplyLevelNamePatch()` / `ResetLevelName()` keep `scrController.txtLevelNameOriginalPosition` in sync with the applied position, so later `SetDefaultText` events no longer yank the title back to its pre-patch position (84fd26f)
- **No more stray best records from mid-level starts**: a run is only saved/settled when it started from floor 0 (`_lastSavedFromStart`); checkpoints and mid-level restarts no longer pollute the best/attempt stats (3b300a2)

### Refactors

- **Overlay code decoupled from concrete game types**: all state access now goes through `GameRefs`; `VersionSafe` and callers were adapted, and `.csproj`/`.gitignore` updated alongside (b66d84b)
- **Pause handling flattened**: removed the `_lastPaused` edge-detection field; canvas visibility now reads `GameRefs.IsPaused` directly each frame in `OverlayMono` (ac86aea)
- **SeedProgress**: progress managers seed the start tile explicitly on show via the new `IOverlayTextManager.SeedProgress` (single-player and coop), giving an immediate refresh when progress display is enabled and showing the start-progress range for mid-level starts; start progress is now calculated as `(floor + 1) / totalTiles` (02a0553)

## v1.1.3 — 2026.07.16

### Features

- **Per-section fonts & font sizes**: separate font and font-size configuration for each overlay section (Main, BPM, Judgement, ComboTitle, ComboVal, Timing, Attempt); "Use Global Font" toggle per slot (ac9a396)
- **UI patch toggles**: independent boolean toggles in Settings — Patch Beta Watermark, Patch Level Name, Reposition Auto Text — each can be enabled/disabled and dynamically reset (46b9dcc)
- **Text effects panel**: global shadow (TMP Underlay) and outline (TMP Outline keyword) with toggles, RGBA color pickers, Width/Softness sliders; changes apply live via `ApplyFontToAll()` + `ShadowManager.ClearCache()`
- **Trilingual localization**: all new UI sections fully translated (EN/KO/CN) via `Tr.Get()` — Text Effects (session) + Section-level font options + UI toggle labels (46b9dcc)
- **Dual-loader architecture**: support for both MelonLoader and UMM via `IModLoader` interface; separate entry assemblies (`JipperOverlayer.Loader.Melon` / `.UMM`); platform-specific build artifacts (e985450)

### Performance

- **Music time throttle**: update interval tightened from 1s → 0.1s (`_lastMusicTimeTick`) for smoother display at minimal CPU cost; added clip‑null/zero‑length fallback using last floor `entryTime` as total duration (71d73ec)

### Bug Fixes

- **Toggle UI**: checkbox and label merged into a single clickable area (c2e80a4)
- **Level name position drifts after death**: `Hide()` now calls `ResetLevelName()` to restore original position/scale/size before nulling cache fields, preventing cumulative offset on scene restart
- **Level name size not restored on mod disable**: `Destroy()` now calls `ResetLevelName()` so scale/sizeDelta revert when mod unloads

### Refactors

- **PatchManager**: removed `Main` dependency; `HarmonyId` stored internally instead of requiring assembly‑scoped id (9f989fc)
- **Awake_Rewind patch removed**: level‑name positioning moved from Harmony patch into `Overlay.UpdateSize()` / `Show()`, giving finer control over when and whether the patch applies (46b9dcc)
- **Extracted `ApplyLevelNamePatch()`**: unified level-name positioning logic from `Show()` and `UpdateSize()` into a single method; always applies patch on `Show()` regardless of cache state (separated save-once from apply-always)
- `ResetLevelName()`: always nulls cache fields at exit (removed early-return skip), ensuring clean state

## v1.1.2 — 2026.07.08

### Features

- **Alpha slider in color editor**: RGBA four-slider layout replaces the previous RGB-only UI; hex input already supported 8-char alpha values

### Bug Fixes

- **ExtendedOverlay `song.time` log spam**: added `_lastMusicTimeSec` guard to `UpdateTime()`, preventing per-frame `AudioSource.time` access when `song.clip` is null (r142+ levels without standard audio clips); log no longer flooded with Unity warnings
- **v136 XPerfect per-player fallback**: when XPerfect doesn't provide `GetPlayerXPerfectCount` methods (v136), per-player getters now redirect to main static values instead of always returning 0
- **DetectApiVersion static property binding**: fixed `CreatePropertyGetter<T, F>` → `CreateStaticPropertyGetter<TField>` for `ADOBase.playerManager` (was throwing on r14x, causing version detection to fall back to v136 path and breaking judgement/XAccuracy display)

### Refactors

- **PatchManager thread safety**: added `lock (_lock)` to all public methods; `List<Type>` → `HashSet<Type>` for O(1) `Contains` lookups
- **Cached reflection utilities**: added 9 helper methods (`GetMethodInfo`, `GetFieldInfo`, `CreateFieldRef`, `CreatePropertyGetter/Setter`, `CreateStaticFieldGetter/Setter`, `CreateStaticPropertyGetter/Setter`) with dictionary caching; used by `VersionSafe` v136 path and `ShadowManager`
- **VersionSafe v136 bindings**: replaced bare `GetField`/`GetValue` reflection with PatchManager cached variants; missing fields now log a warning before falling back to defaults
- **Settings JSON migration**: replaced UMM default XML serialization with `Newtonsoft.Json`; existing `Settings.xml` auto-migrates to `Settings.json` on first load, then deletes the old XML file

## v1.1.1 — 2026.06.04

### Features

- **ComboLineReversed**: new toggle to swap the vertical order of the combo number and combo title label; animation anchor adapts to both orientations (3 Tr keys: EN/KO/CN)
- **ShowAutoInXPerfect**: when XPerfect mode is active, optionally show the auto-tile perfect count in orange (`#FF8000`) after the `−Perfect` value

### Refactors

- **ExtendedOverlay State/Death/PurePerfect via `IOverlayTextManager`**: moved all three Extended-overlay helper methods (`UpdateDeath`, `UpdateState`, `CheckPurePerfect`, `GetTooJudgement`) out of `ExtendedOverlayModule` and into `IOverlayTextManager`; both `OverlayTextManagerNormal` and `OverlayTextManagerCoop` now implement them, enabling full coop-aware ExtendedOverlay display
- **Coop ExtendedOverlay Death/State**: `OverlayTextManagerCoop` now renders per-player death counts and state labels in each player's color, with `IsPurePerfect` checked independently per player
- **`_mono` field cache**: `OverlayMono` component reference stored as `_mono` field at construction; replaces repeated `GetComponent<OverlayMono>()` calls in `UpdateCombo`, `Show()`, and `Hide()`
- **Static `StringBuilder` pools**: `_judgementSb`, `_attemptSb`, `_bpmSb`, `_comboSb`, `_timingSb` declared as static fields; eliminates per-frame heap allocations across `BuildJudgementString`, `UpdateAttempts`, `BuildBpmText`, `UpdateCombo`, and `UpdateTimingScale`
- **`UpdateTimingScale` early-exit**: value cached in `_lastTimingScale`; text rebuild skipped when scale changes less than 0.001%
- **`OutExpoChange` lookup table**: combo animation easing replaced with a 31-entry pre-built float array (`_expTable`), removing `Math.Pow` calls per animation frame
- **`OverlayMono.Update` guard**: added `!Overlay.GameObject.activeSelf` check to skip update loop when overlay is hidden

## v1.1.0 — 2026.06.02

### Features
- Full ExtendedOverlay color customization: 3 gradients (JCombo/JDeath/JTiming) + 11 static colors (8 states + FPS/Author/Start)
- Display order: reorder main stack elements with ▲▼ (General 7 items, ExtendedOverlay 13 items)
- BPM line order: reorder TBPM/CBPM/KPS lines independently
- BPM line visibility: per-line ✓ toggle to show/hide each BPM line
- Attempt line order: swap Attempt/Full Attempt display order
- 14 new Tr keys for state colors + 23 keys for display order (EN/KO/CN)

### Refactors
- Settings folder namespace: JipperOverlayer.Overlayer.Settings → JipperOverlayer.Overlayer (fixes Settings type collision)
- DrawReorderList helper: unified ▲▼/✓ UI for all order lists, 3 callers share 1 implementation (-45 lines)
- BPM text building: extracted shared BuildBpmText() static method, used by both General and Extended overlay

### Bug Fixes
- ColorPerDictionary.GetColor cache: added noCache parameter for static color updates
- EnsureDefaults() migration: detect stale colors.json and reset transparent (a==0) colors
- FPS/Author/Start text: label white via <color=white>, value takes configured color
- BPM/Combo colors: added missing reset buttons in General section
- State colors: all 8 conditions fully translated with "Color"/"색상"/"颜色" suffix
- Empty reference guard: null-check in SetupLocationMain to prevent NRE from stale config
- Config migration: auto-filter invalid IDs from display order arrays on load
- BPM cache: DirtyBpmCache() forces text rebuild when visibility/order changes

## v1.0.8 — 2026.06.02

feat: integrate XPerfect counter into judgement display

Add optional integration with XPerfect mod:
- Detect XPerfect availability via UnityModManager and cache delegates
- Replace perfect counts in judgement line with +Perfect / X-Perfect / -Perfect
- Ensure correct execution order with HarmonyAfter
- Handle dynamic enable/disable of XPerfect via OnToggle event
- Add settings toggle "Show XPerfect in Judgement"

## v1.0.7 — 2026-05-31

- All custom positions changed to pixel offsets (position += offset), not affected by alignment
- New PosSlide2: XY on the same line, -2000~2000 range, integer pixel values
- Tr.cs: Added Coop and 11 position tags Key, trilingual translation
- Position grouping fold: Main/BPM, Judge(P1~P4), Others
- FPS refresh rate slider indented below ShowFPS, hidden when turned off
- DecimalPrecision remove extra {} blocks, indentation alignment
- Attempt added Coop independent offset field
- ApplyFontToAll remove redundant try-catch
- Configuration migration: ConfigVersion 0→2, old PX/PY converted to offset

- Change JudgementText/_judgementObject to [4] array
- SetupLocationJudgement: P1/P3 x=-250, P2/P4 x=250  First row y=35, Second row y=5 (same as single-player default height)
- UpdateJudgement: Read per-player marginTrackers in coop mode
- Settings: P1~P4 JudgePX/PY sliders, default values aligned with two-column layout
- Move Attempt text to x=550 in multiplayer mode to avoid overlap
- In Show(), set up SetupLocationJudgement first, then UpdateJudgement

- Title text updates in real time, pausing switching ExtendedOverlay does not lose text, DecimalPrecision injection, code cleanup

## v1.0.6 — 2026-05-30

### Bug Fixes
- Fix version detection for game API changes: detect v141+ via scrMarginTracker and ADOBase.playerManager instead of removed scrController.playerManager
- Fix percentAcc/percentXAcc delegate bindings: use ADOBase.playerManager (static) instead of scrController.instance.playerManager (removed property)

## v1.0.5 — 2026-05-30

### Features
- Customizable text labels: all overlay labels can be customized via Custom Labels settings panel
- Label presets: English / Korean / Chinese one-click presets
- FPS refresh rate slider (0.05~1.0s) for Extended overlay
- Settings UI reorganized with collapsible panels (General/Display/ExtendedOverlay/Alignment/Labels)

### Refactors
- Replaced overlay inheritance with ExtendedOverlayModule composition (-405 lines)
- Removed all unused virtual keywords (Overlay 13, OverlayTextManagerCoop 4, OverlayTextManagerNormal 3)
- Renamed YellowCombo → AllowELCombo for accurate naming (EL = Early/Late judgment)
- Settings.OnGUI split into 5 collapsible sections with sub-folders

### Bug Fixes
- PlanetMoveToNextFloorPatch: include ExtendedOverlay settings in registration condition
- Combo patches: require ShowCombo guard
- Show(): call SetupLocationMain when ExtendedOverlay is active regardless of standard settings
- RefreshVisibility: actively refresh BPM/Combo/Judgement/TimingScale/ProgressBar when toggled on
- Fix UpdateDeath division-by-zero when currentSeqID == StartTile
- Fix GUI.changed false-positive triggering unnecessary overlay updates
- Fix time label cache not refreshing when edited in Custom Labels panel

## v1.0.4.2-preview — 2026-05-30

- Fix Chinese translations
- Fix value update issues when toggling settings

## v1.0.4.1-preview — 2026-05-30

Same as v1.0.4, preview release for testing.

## v1.0.4 — 2026-05-30

### Refactors
- Replaced overlay inheritance with ExtendedOverlayModule composition (-405 lines)
  - Deleted overlay base classes from the old extended module layout
  - Created ExtendedOverlayModule.cs as composable module
  - Overlay fields changed from protected to internal for ExtendedOverlayModule access
  - PurePerfectColor changed to public static readonly
- Removed all unused virtual keywords (Overlay 13, OverlayTextManagerCoop 4, OverlayTextManagerNormal 3)
- Removed redundant BpmSettings.BpmColorMax wrapper; callers use Main.Settings.BpmColorMax directly
- Renamed YellowCombo → AllowELCombo for accurate naming (EL = Early/Late judgment)
- Removed redundant UpdateState() call in RdcSetAutoPatch

### Bug Fixes
- PlanetMoveToNextFloorPatch: include ExtendedOverlay settings in registration condition so State/Death/Start/Timing update when all standard settings are off
- Combo patches: require ShowCombo to prevent combo updating when disabled
- Show(): call SetupLocationMain when ExtendedOverlay is active regardless of standard settings
- RefreshVisibility: actively refresh BPM/Combo/Judgement/TimingScale/ProgressBar when toggled on

## v1.0.2 — 2026-05-29

### Features
- Configurable text alignment: per-element 3x3 alignment grid (TL/T/TR/L/C/R/BL/B/BR)
- Font style toggles: Bold, Italic, Underline, Strikethrough, Highlight per element

### Fixes
- Custom fonts: shadow material cache keyed by font asset (not alpha), GetFontMaterial
  reflection for cross-Unity-version compatibility, font selection persisted by name
- Font list no longer polluted by other mods' file-loaded fonts (path-name filter)
- PlayCount.Save: null-data Hash keys no longer cause NRE
- Combo "Perfect" text animation restored after ContentSizeFitter removal
- RefreshPatches empty catches now log warnings
- PatchManager.ApplyAll skips already-applied patches (no double-patch)
  Fix Combo title-value spacing: restore ContentSizeFitter with Unconstrained width

- horizontalFit = Unconstrained (keep 300px width for alignment)
- verticalFit = PreferredSize (auto-height, proper title-to-value spacing)
- OverlayMono.ComboAnim reverted to sizeDelta.y (not preferredHeight)

  Remove planet speed from PlayCount Multiplier

  Multiplier no longer includes VersionSafe.GetPlanetSpeed (which changes
  mid-level with BPM events), only song.pitch (constant per level).
  Fixes attempt count key mismatch when speed changes during gameplay.

### Refactors
- RegisterChangeStatePatch: 30-line reflection search replaced with direct [HarmonyPatch]
- Game API method targets use nameof() where compile-accessible
- Tr.cs: removed obsolete Get(string) overload and _keyMap dictionary
- All settings labels unified through Tr.Get(Key) (no hardcoded strings)
- RegisterPatchesSafe removed (dead duplicate)

### Architecture & Performance
- OverlayMono MonoBehaviour: per-frame update moved out of UMM OnUpdate
- Combo animation: Stopwatch polling replaced with coroutine (zero idle cost)
- OverlayMono disabled when overlay hidden (no per-frame overhead in menus)
- Merged 3 MoveToNextFloor Harmony patches into 1 (fewer detours per tile)
- Tr.cs: flattened to array index instead of Dictionary lookup
- StringBuilder for BPM/Judgement/FPS text building
- ColorToHex: char array lookup instead of ToString(X2)
- Shadow materials cached by alpha
- ColorPerDictionary: cached GUIStyle, one-entry color cache
- Coop string arrays cached (no re-allocation per update)
- JOverlay timing list: running sum instead of O(n) per hit
- Time labels cached, only rebuilt on change

### Bug Fixes
- PlayCount.Save: write to .tmp first, then atomically replace (was truncating file on failure)
- Added null guard in Save() preventing empty file writes
- ColorChanged no longer calls redundant RefreshVisibility on every edit
- RepositionAutoText caches component reference (was FindObjectsOfTypeAll per frame)
- PlayCount data now persists correctly across sessions
