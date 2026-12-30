using System;
using System.Globalization;
using System.IO;

namespace Sest.RuntimeFixes;

internal sealed class CostWindowState
{
	internal float X = 12f;

	internal float Y = 170f;

	internal float Width = 570f;

	internal float Height = 560f;

	internal bool Positioned;

	// The compact mission panel keeps its own place and size (its own file),
	// with smaller limits, and starts at the right edge as the tracker's does.
	internal float DefaultWidth = 570f;

	internal float DefaultHeight = 560f;

	internal float MinWidth = 360f;

	internal float MinHeight = 300f;

	internal bool StartsRight;

	internal static CostWindowState Compact()
	{
		return new CostWindowState
		{
			Y = 96f,
			Width = 320f,
			Height = 290f,
			DefaultWidth = 320f,
			DefaultHeight = 290f,
			MinWidth = 260f,
			MinHeight = 160f,
			StartsRight = true
		};
	}

	// The compact panel's saved place and size. Before it had one (up to 1.2.18
	// it was a second, larger list with its own file) only the place is taken
	// over: the upper right corner stays where the player put it.
	internal static CostWindowState CompactFrom(string saved, string older)
	{
		CostWindowState now = Parse(saved, Compact());
		if (now.Positioned)
		{
			return now;
		}
		CostWindowState was = Parse(older, Compact());
		if (was.Positioned)
		{
			now.X = Math.Max(0f, was.X + was.Width - now.Width);
			now.Y = was.Y;
			now.Positioned = true;
		}
		return now;
	}

	internal void Fit(CostBounds area, bool menu)
	{
		if (float.IsNaN(Width) || float.IsInfinity(Width))
		{
			Width = DefaultWidth;
		}
		if (float.IsNaN(Height) || float.IsInfinity(Height))
		{
			Height = DefaultHeight;
		}
		if (float.IsNaN(X) || float.IsInfinity(X))
		{
			X = area.Left;
		}
		if (float.IsNaN(Y) || float.IsInfinity(Y))
		{
			Y = area.Top;
		}
		Width = Math.Min(area.Width, Math.Max(Math.Min(MinWidth, area.Width), Width));
		Height = Math.Min(area.Height, Math.Max(Math.Min(MinHeight, area.Height), Height));
		if (menu && !Positioned)
		{
			Y = area.Top;
		}
		if (StartsRight && !Positioned)
		{
			X = area.Right - Width;
		}
		X = Math.Max(area.Left, Math.Min(X, area.Right - Width));
		Y = Math.Max(area.Top, Math.Min(Y, area.Bottom - Height));
	}

	internal string Encode()
	{
		return string.Join("|", "1", X.ToString("R", CultureInfo.InvariantCulture), Y.ToString("R", CultureInfo.InvariantCulture), Width.ToString("R", CultureInfo.InvariantCulture), Height.ToString("R", CultureInfo.InvariantCulture));
	}

	internal static CostWindowState Parse(string text)
	{
		return Parse(text, new CostWindowState());
	}

	// Fills the given defaults from a saved "1|X|Y|Width|Height" line.
	internal static CostWindowState Parse(string text, CostWindowState costWindowState)
	{
		string[] array = (text ?? string.Empty).Trim().Split('|');
		if (array.Length != 5 || array[0] != "1")
		{
			return costWindowState;
		}
		float[] array2 = new float[4];
		for (int i = 0; i < 4; i++)
		{
			if (!float.TryParse(array[i + 1], NumberStyles.Float, CultureInfo.InvariantCulture, out array2[i]) || float.IsNaN(array2[i]) || float.IsInfinity(array2[i]) || array2[i] < 0f || array2[i] > 100000f)
			{
				return costWindowState;
			}
		}
		if (array2[2] < 100f || array2[3] < 100f)
		{
			return costWindowState;
		}
		costWindowState.X = array2[0];
		costWindowState.Y = array2[1];
		costWindowState.Width = array2[2];
		costWindowState.Height = array2[3];
		costWindowState.Positioned = true;
		return costWindowState;
	}

	internal void Save(string path)
	{
		try
		{
			if (File.Exists(path))
			{
				string text = File.ReadAllText(path);
				if (!text.TrimStart().StartsWith("1|", StringComparison.Ordinal))
				{
					return;
				}
			}
			Directory.CreateDirectory(Path.GetDirectoryName(path));
			string text2 = path + ".tmp";
			File.WriteAllText(text2, Encode());
			if (File.Exists(path))
			{
				File.Replace(text2, path, null);
			}
			else
			{
				File.Move(text2, path);
			}
		}
		catch (Exception error)
		{
			Api.LogFailure("cost-window position stays in memory", error);
		}
	}
}
