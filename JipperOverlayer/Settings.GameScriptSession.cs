using System;

namespace JipperOverlayer;

public partial class Settings
{
    internal void InheritGameScripts(Settings previous)
    {
        if (previous == null) throw new ArgumentNullException(nameof(previous));
        _gameScriptState = previous.GameScriptState();
        EnableGameScriptPatches = previous.EnableGameScriptPatches;
        _patchScriptStatus = previous._patchScriptStatus;
        // Drafts belong to the profile, approvals to the current process. Reassociate
        // draft ids without reading disk or changing the installed patch batch.
        _patchScriptDirty = _gameScriptState.AttachDrafts(GameScriptPatchList);
    }
}
