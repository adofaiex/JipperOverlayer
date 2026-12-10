using System;
using UnityEngine;

namespace JipperOverlayer;

public static partial class Main
{
    public static Action RegisterInactiveProfileWindow(Func<bool> isInactive)
    {
        var host = new GameObject("JipperOverlayer inactive profiles");
        host.AddComponent<InactiveProfilesWindow>().IsInactive = isInactive;
        UnityEngine.Object.DontDestroyOnLoad(host);
        return () => UnityEngine.Object.Destroy(host);
    }
}

// UMM suppresses both of its callbacks when a loaded mod is inactive.
internal sealed class InactiveProfilesWindow : MonoBehaviour
{
    internal Func<bool> IsInactive;
    private Rect _window = new(80, 80, 550, 420);
    private Vector2 _scroll;
    private bool _visible;

    private void Update()
    {
        if (!IsInactive())
        {
            _visible = false;
            return;
        }

        Settings.RunPendingProfileAction();
        if (Input.GetKeyDown(KeyCode.F7)) _visible = !_visible;
    }

    private void OnGUI()
    {
        if (!_visible || !IsInactive() || Main.Settings == null) return;
        _window = GUILayout.Window(GetInstanceID(), _window, DrawWindow, "Jipper Overlayer · Profiles (F7)");
    }

    private void DrawWindow(int id)
    {
        _scroll = GUILayout.BeginScrollView(_scroll);
        Main.Settings.DrawProfilesSection(standalone: true);
        GUILayout.EndScrollView();
        if (GUILayout.Button("Close")) _visible = false;
        GUI.DragWindow(new Rect(0, 0, 10000, 24));
    }
}
