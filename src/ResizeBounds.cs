using System;
using System.Windows;

namespace Freeworker
{
    internal static class ResizeBounds
    {
        // The pointer offsets and bounds are all relative to the start of the drag.
        public static Rect Compute(Rect start, Rect workArea, int horizontal, int vertical, double dx, double dy)
        {
            Rect result = start;
            // Clamp against the work area last so even a small screen fits.
            if (horizontal < 0)
            {
                result.X = Math.Max(workArea.Left, Math.Min(start.Left + dx, start.Right - 244));
                result.Width = start.Right - result.X;
            }
            else if (horizontal > 0)
            {
                double right = Math.Min(workArea.Right, Math.Max(start.Right + dx, start.Left + 244));
                result.Width = right - start.Left;
            }
            if (vertical < 0)
            {
                result.Y = Math.Max(workArea.Top, Math.Min(start.Top + dy, start.Bottom - 160));
                result.Height = start.Bottom - result.Y;
            }
            else if (vertical > 0)
            {
                double bottom = Math.Min(workArea.Bottom, Math.Max(start.Bottom + dy, start.Top + 160));
                result.Height = bottom - start.Top;
            }
            return result;
        }
    }
}
