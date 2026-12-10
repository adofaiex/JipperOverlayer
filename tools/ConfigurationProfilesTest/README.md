# Configuration profile checks

Run from the repository root:

```powershell
dotnet run --project tools/ConfigurationProfilesTest -c Release
```

The executable directly links the production `ConfigurationProfiles` catalog, `Loader.WriteAllTextAtomic` and loader interface. It uses real temporary files, then removes only the uniquely named directory it created. The tests do not launch the game or touch installed mod settings.

Coverage includes legacy import, Unicode names, outgoing edits, restart selection, read-only profile listings, isolated snapshots and verbatim date-like text. Recovery checks cover invalid or missing primaries, a locked repair followed by a retry, rotation on the next save, and rollback on filesystems without atomic replace. The suite also checks failed switches, corrupt catalogs, and name/count limits.

The JSON snapshots here are fixtures, not a Unity integration test of the full `Settings` class. The production UI and snapshot serializer compile in the main Release build. In-game acceptance is still required for font/material/template refresh and the real UMM/Melon event loop.

`tools/GameScriptPatchTest` additionally links the real `Main.Profiles.cs` and `Settings.GameScriptSession.cs` application methods. It checks conditional-patch refresh, unconditional size refresh, and sharing in-memory script approvals across profile changes—including revoke/disable with a failed disk write—against a real Harmony fixture and production script store. Its Unity/layout and ordinary Settings boundary objects are still test doubles, not an in-game rendering assertion.

## In-game acceptance checklist

1. Open **多配置 / Configuration profiles**, duplicate the current setup with a distinct name. Check that creation does not switch away from the current setup.
2. Change text templates, colors, an animated custom row, fonts and positions. Switch to the copy, then back: all outgoing edits should be restored, without increasing the attempt count merely because a profile changed.
3. Use a color reset or label immediate-save control, then restart after saving: edits must survive in the active profile. Check that the selected profile survives restart.
4. Switch while playing, paused, and outside a level; inspect static Chinese glyphs, animated rows, built-in visibility, custom row grouping and native progress-bar/title behavior.
5. In both loaders, disable the mod and duplicate or switch a profile. Press F7 in UMM after disabling a loaded mod. The action should complete without enabling the overlay, and should not run again on re-enable.
6. Rename the active profile; create a default setup; switch away from and delete an inactive profile only after checking confirmation.
7. Confirm that game JS patch drafts do not become approved simply by switching profiles, and that globally approved patches retain their original activation state.
8. Give A and B different scales and offsets. Move a handle in A and switch to B with the layout editor open. The numeric field should show B's scale. Undo must leave B's original offsets intact until you make an edit in B; undoing that edit should restore B's offsets.

For recovery checks, work on copied files outside the real mod directory rather than intentionally corrupting the user's live configuration.
