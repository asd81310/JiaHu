using Godot;
using JiaHu.Core;

namespace JiaHu.Client;

public partial class Main : Control
{
    public override void _Ready()
    {
        var banner = CoreInfo.GetBootBanner();
        var statusLabel = GetNodeOrNull<Label>("StatusLabel");
        if (statusLabel is not null)
        {
            statusLabel.Text = banner;
        }

        GD.Print(banner);
    }
}
