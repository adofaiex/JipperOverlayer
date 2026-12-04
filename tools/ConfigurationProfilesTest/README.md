# Configuration profile checks

Run from the repository root:

```powershell
dotnet run --project tools/ConfigurationProfilesTest -c Release
```

The executable directly links the production `ConfigurationProfiles` catalog, `Loader.WriteAllTextAtomic` and loader interface. It uses real temporary files, then removes only the uniquely named directory it created. The tests do not launch the game or touch installed mod settings.

Coverage: initial legacy snapshot, Unicode names, outgoing edit preservation, restart selection, settings/colors/labels snapshot integrity, defensive copies, rename/create/delete constraints, failed writes (including switch), malformed/null/invalid-selection/semantic primary recovery, preservation when both copies are corrupt, the 32-profile limit, and names not being used as paths.

The JSON snapshots here are fixtures, not a Unity integration test of the full `Settings` class. The production UI and snapshot serializer compile in the main Release build. In-game acceptance is still required for font/material/template refresh and the real UMM/Melon event loop.

`tools/GameScriptPatchTest` additionally links the real `Main.Profiles.cs` and `Settings.GameScriptSession.cs` application methods. It checks conditional-patch refresh, unconditional size refresh, and sharing in-memory script approvals across profile changes—including revoke/disable with a failed disk write—against a real Harmony fixture and production script store. Its Unity/layout and ordinary Settings boundary objects are still test doubles, not an in-game rendering assertion.

## In-game acceptance checklist

1. Open **多配置 / Configuration profiles**, duplicate the current setup with a distinct name. Check that creation does not switch away from the current setup.
2. Change text templates, colors, an animated custom row, fonts and positions. Switch to the copy, then back: all outgoing edits should be restored, without increasing the attempt count merely because a profile changed.
3. Use a color reset or label immediate-save control, then restart after saving: edits must survive in the active profile. Check that the selected profile survives restart.
4. Switch while playing, paused, and outside a level; inspect static Chinese glyphs, animated rows, built-in visibility, custom row grouping and native progress-bar/title behavior.
5. Disable the mod and use the settings panel to switch a profile; it should execute at the next Layout pass even if UMM is not calling OnUpdate.
6. Rename the active profile; create a default setup; switch away from and delete an inactive profile only after checking confirmation.
7. Confirm that game JS patch drafts do not become approved simply by switching profiles, and that globally approved patches retain their original activation state.

For recovery checks, work on copied files outside the real mod directory rather than intentionally corrupting the user's live configuration.
