using System.ComponentModel;

namespace Sest.RuntimeFixes;

// View model of the Noesis window that carries the Coordinated Strike F8 panel
// while it is popped out. The panel itself stays the author's IMGUI; SEST draws
// it into a texture shown by this window (see StrikePopOut).
public sealed class StrikePanelViewModel : INotifyPropertyChanged
{
	private string title = "COORDINATED STRIKE";

	public string Title => title;

	public event PropertyChangedEventHandler PropertyChanged;

	internal void SetTitle(string value)
	{
		if (!string.IsNullOrEmpty(value) && value != title)
		{
			title = value;
			PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Title"));
		}
	}
}
