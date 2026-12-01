using System.Globalization;

namespace QueueSimulator.Web.Services;

/// <summary>A legend entry: the series name and the CSS class that gives its colour. Line = shown as a line, not a box.</summary>
public sealed record ChartKey(string Name, string Css, bool Line = false);

/// <summary>
/// One column of a column chart (one customer).
/// Parts are stacked from bottom to top (one part for a simple column).
/// Css can give a single-part column its own colour (for example its priority); Note is an extra tooltip line.
/// </summary>
public sealed record ColumnDatum(int Key, IReadOnlyList<double> Parts, string? Css = null, string? Note = null);

/// <summary>A step line: each point's value holds until the next point (for example the queue length).</summary>
public sealed record StepSeries(string Name, string Css, IReadOnlyList<(double X, double Y)> Points);

/// <summary>Small helpers for drawing the charts: axis steps and column shapes.</summary>
public static class ChartMath
{
    /// <summary>A round step size (1, 2, 2.5 or 5 × 10ⁿ) so that about "count" steps cover the range.</summary>
    public static double NiceStep(double range, int count = 4)
    {
        if (!(range > 0) || !double.IsFinite(range))
        {
            return 1;
        }

        double rawStep = range / count;
        double power = Math.Pow(10, Math.Floor(Math.Log10(rawStep)));   // 1, 10, 100, …
        double fraction = rawStep / power;                               // between 1 and 10

        double nice;
        if (fraction <= 1)
        {
            nice = 1;
        }
        else if (fraction <= 2)
        {
            nice = 2;
        }
        else if (fraction <= 2.5)
        {
            nice = 2.5;
        }
        else if (fraction <= 5)
        {
            nice = 5;
        }
        else
        {
            nice = 10;
        }
        return nice * power;
    }

    /// <summary>Axis values 0, step, 2 × step, … up to the first value at or above max.</summary>
    public static List<double> Ticks(double max, int count = 4)
    {
        if (!(max > 0))
        {
            return new List<double> { 0, 1 };
        }

        double step = NiceStep(max, count);
        var ticks = new List<double>();
        double value = 0;
        while (true)
        {
            ticks.Add(Math.Round(value, 10));
            if (value >= max - 1e-9)
            {
                break;
            }
            value = value + step;
        }
        return ticks;
    }

    /// <summary>A whole-number step (for customer numbers or counts) that gives at most about "count" labels.</summary>
    public static int IntegerStep(double range, int count = 8)
    {
        int step = (int)Math.Ceiling(NiceStep(range, count));
        return Math.Max(1, step);
    }

    /// <summary>The SVG shape of a column: straight at the bottom, with 4 px rounded corners at the top.</summary>
    public static string Column(double x, double width, double top, double bottom, bool roundTop = true)
    {
        double height = bottom - top;
        if (height <= 0 || width <= 0)
        {
            return "";
        }

        double r = 0;
        if (roundTop)
        {
            r = Math.Min(4, Math.Min(width / 2, height));
        }

        // Up the left side, round the top-left corner, across the top, round the top-right corner, down the right side.
        return $"M{N(x)} {N(bottom)}"
             + $"V{N(top + r)}"
             + $"Q{N(x)} {N(top)} {N(x + r)} {N(top)}"
             + $"H{N(x + width - r)}"
             + $"Q{N(x + width)} {N(top)} {N(x + width)} {N(top + r)}"
             + $"V{N(bottom)}Z";
    }

    /// <summary>A number with at most 2 decimals, for SVG coordinates.</summary>
    public static string N(double value)
    {
        return Math.Round(value, 2).ToString(CultureInfo.InvariantCulture);
    }
}
