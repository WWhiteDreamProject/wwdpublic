using Robust.Client.UserInterface.Controls;

namespace Content.Client._White.UserInterface.Controls;

public static class ColorSelectorSlidersExtensions
{
    /// <summary>
    /// Hides the textual color description (e.g. "light yellow") that <see cref="ColorSelectorSliders"/>
    /// shows next to its RGB/HSV selector.
    /// </summary>
    /// <remarks>
    /// The label is a private member of the engine control and there is no API to turn it off,
    /// so the only content-side option is to hide it in the control tree:
    /// ColorSelectorSliders -> root box -> header box -> description label.
    /// </remarks>
    public static void HideColorDescription(this ColorSelectorSliders selector)
    {
        var header = selector.GetChild(0).GetChild(0);

        foreach (var child in header.Children)
        {
            if (child is Label label)
                label.Visible = false;
        }
    }
}
