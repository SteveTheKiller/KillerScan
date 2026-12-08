using System.Windows;
using System.Windows.Input;

namespace KillerScan.Services
{
    /// <summary>
    /// Left and Right for a handler that moves something across the layout, such as the sidebar to a side.
    /// In a right-to-left interface the layout is mirrored, so the arrow that points left on screen means
    /// what Right means in code. WPF's own keyboard navigation does the same swap; a handler of our own has
    /// to ask for it. Drawings pinned left to right (the topology map, the terminal) keep the raw keys.
    /// </summary>
    internal static class MirroredKeys
    {
        internal static Key Logical(Key key, FlowDirection flow) =>
            flow != FlowDirection.RightToLeft ? key : key switch
            {
                Key.Left => Key.Right,
                Key.Right => Key.Left,
                _ => key,
            };
    }
}
