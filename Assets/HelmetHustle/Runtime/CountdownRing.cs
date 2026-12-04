using UnityEngine;
using UnityEngine.UIElements;

namespace HelmetHustle
{
    // A circular countdown for the HUD (post-submission polish): the coloured arc empties clockwise from
    // 12 o'clock as time runs out, the seconds left sit in the middle and a caption names the action.
    // An optional milestone tick marks a stage inside the countdown (the trunk unlock in a Hold-E search).
    // Pure presentation: it only draws the numbers HustleUI gives it.
    [UxmlElement]
    public partial class CountdownRing : VisualElement
    {
        public const float Thickness = 9f;

        readonly VisualElement dial;
        readonly Label time, caption;
        float elapsed, milestone = -1f;
        Color color = new Color(.95f, .55f, .16f);

        public float Elapsed => elapsed;
        public string Caption => caption.text;
        public string TimeText => time.text;

        public CountdownRing()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("countdown-ring");
            // The dial is a fixed square that draws the ring; the caption pill below sizes to its text.
            dial = new VisualElement { pickingMode = PickingMode.Ignore };
            dial.AddToClassList("countdown-ring__dial");
            time = new Label { pickingMode = PickingMode.Ignore };
            time.AddToClassList("countdown-ring__time");
            caption = new Label { pickingMode = PickingMode.Ignore };
            caption.AddToClassList("countdown-ring__caption");
            dial.Add(time);
            Add(dial);
            Add(caption);
            dial.generateVisualContent += Draw;
        }

        // elapsedFraction 0..1 of the whole countdown; milestone is a fraction in (0, 1) or negative for none.
        public void Set(float elapsedFraction, float secondsLeft, string captionText, Color ringColor, float milestoneFraction = -1f)
        {
            elapsedFraction = Mathf.Clamp01(elapsedFraction);
            if (Mathf.Abs(elapsedFraction - elapsed) > .0005f || ringColor != color || !Mathf.Approximately(milestoneFraction, milestone))
            {
                elapsed = elapsedFraction; color = ringColor; milestone = milestoneFraction;
                dial.MarkDirtyRepaint();
            }
            var seconds = SecondsText(secondsLeft);
            if (time.text != seconds) time.text = seconds;
            if (caption.text != captionText) caption.text = captionText;
        }

        public static string SecondsText(float secondsLeft) =>
            Mathf.Max(0f, secondsLeft).ToString(secondsLeft < 10f ? "0.0" : "0", System.Globalization.CultureInfo.InvariantCulture) + "s";

        void Draw(MeshGenerationContext context)
        {
            var rect = dial.contentRect;
            var size = Mathf.Min(rect.width, rect.height);
            if (size < 4f) return;
            var center = rect.center;
            var radius = size * .5f - Thickness * .5f - 1f;
            var painter = context.painter2D;

            // A dark disc behind everything keeps the ring and numbers readable over any scene.
            painter.fillColor = new Color(.08f, .09f, .11f, .62f);
            painter.BeginPath();
            painter.Arc(center, size * .5f, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.Fill();

            painter.lineWidth = Thickness;
            painter.lineCap = LineCap.Butt;

            // Track, then the time that is left (shrinking clockwise from the top).
            painter.strokeColor = new Color(1f, 1f, 1f, .16f);
            painter.BeginPath();
            painter.Arc(center, radius, Angle.Degrees(0f), Angle.Degrees(360f));
            painter.Stroke();

            var left = 1f - elapsed;
            if (left > .002f)
            {
                painter.strokeColor = color;
                painter.lineCap = LineCap.Round;
                painter.BeginPath();
                painter.Arc(center, radius, Angle.Degrees(-90f + 360f * elapsed), Angle.Degrees(270f));
                painter.Stroke();
            }

            if (milestone > .01f && milestone < .99f)
            {
                var angle = (-90f + 360f * milestone) * Mathf.Deg2Rad;
                var direction = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
                painter.lineCap = LineCap.Round;
                painter.lineWidth = 3f;
                painter.strokeColor = elapsed >= milestone ? new Color(1f, 1f, 1f, .45f) : Color.white;
                painter.BeginPath();
                painter.MoveTo(center + direction * (radius - Thickness * .9f));
                painter.LineTo(center + direction * (radius + Thickness * .9f));
                painter.Stroke();
            }
        }
    }
}
