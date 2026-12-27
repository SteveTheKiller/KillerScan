using System.Reflection;
using System.Runtime.CompilerServices;
using Avalonia.Input;
using Avalonia.Input.Raw;

namespace KillerFamily.Compat;

/// <summary>Lets go of a mouse button whose release never comes. Under Wayland the desktop takes the pointer when the
/// title bar is pressed to move the window, and it keeps the release for itself. Avalonia 12 goes on counting that
/// button as held: until the next left click, every right click was lost and moving the pointer looked like a drag.
/// The desktop never takes the pointer out of a window while a button is held for it, so a pointer that left holds none.</summary>
internal static class WaylandPointer
{
    private const BindingFlags Hidden = BindingFlags.Static | BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    private const RawInputModifiers Buttons = RawInputModifiers.LeftMouseButton | RawInputModifiers.RightMouseButton
        | RawInputModifiers.MiddleMouseButton | RawInputModifiers.XButton1MouseButton | RawInputModifiers.XButton2MouseButton;

    /// <summary>Call once on the UI thread, when the app starts under Wayland.</summary>
    internal static void Start()
    {
        // Every name is written out in place, so the native build keeps these members.
        var manager = Type.GetType("Avalonia.Input.InputManager, Avalonia.Base")?.GetProperty("Instance", Hidden)?.GetValue(null);
        if (Type.GetType("Avalonia.Input.InputManager, Avalonia.Base")?.GetProperty("PreProcess", Hidden) is { } events && manager != null
            && events.GetValue(manager) is IObservable<RawInputEventArgs> input) input.Subscribe(new Watcher());
        else System.Diagnostics.Trace.WriteLine("A button stays held after a window move, Avalonia's input manager has changed.");
    }

    private sealed class Watcher : IObserver<RawInputEventArgs>
    {
        private RawInputModifiers _held;

        public void OnNext(RawInputEventArgs args)
        {
            if (args is not RawPointerEventArgs e || e is RawTouchEventArgs) return;
            var type = TypeOf(e);
            var given = Modifiers(e);
            if (type == RawPointerEventType.LeaveWindow) _held = RawInputModifiers.None;
            // A release leaves its own button out of the modifiers already.
            _held = _held & given | Down(type);
            var stale = given & Buttons & ~_held;
            if (stale != RawInputModifiers.None) SetModifiers(e, given & ~stale);
        }

        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_Type")]
        private static extern RawPointerEventType TypeOf(RawPointerEventArgs e);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "get_InputModifiers")]
        private static extern RawInputModifiers Modifiers(RawPointerEventArgs e);
        [UnsafeAccessor(UnsafeAccessorKind.Method, Name = "set_InputModifiers")]
        private static extern void SetModifiers(RawPointerEventArgs e, RawInputModifiers value);

        public void OnCompleted() { }
        public void OnError(Exception error) { }

        private static RawInputModifiers Down(RawPointerEventType type) => type switch
        {
            RawPointerEventType.LeftButtonDown => RawInputModifiers.LeftMouseButton,
            RawPointerEventType.RightButtonDown => RawInputModifiers.RightMouseButton,
            RawPointerEventType.MiddleButtonDown => RawInputModifiers.MiddleMouseButton,
            RawPointerEventType.XButton1Down => RawInputModifiers.XButton1MouseButton,
            RawPointerEventType.XButton2Down => RawInputModifiers.XButton2MouseButton,
            _ => RawInputModifiers.None,
        };
    }
}
