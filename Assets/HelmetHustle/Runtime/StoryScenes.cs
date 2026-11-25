using System.Globalization;

namespace HelmetHustle
{
    // Owner: Trúc. Đại Ca's story scenes (GDD 1.5 "Intro Sequence" and "In-Game Storytelling Approach"), as text
    // and still images instead of cutscenes (plan scope cut). The between-round and end-of-match scenes are the
    // Results and Match Victory screens, which already carry Đại Ca's lines (HustleUI.DaiCa*).
    public static class StoryScenes
    {
        public readonly struct Frame
        {
            // Resources/Story/<Image>.png; empty for the title card, which is text only.
            public readonly string Image;
            public readonly string Caption;
            // Replaces Caption in Solo Practice, which has no lobby; null when the caption is the same.
            public readonly string SoloCaption;
            public readonly string Speaker;
            // The spoken line in Vietnamese, with an English gloss under it.
            public readonly string Line;
            public readonly string Gloss;

            public Frame(string image, string caption, string speaker, string line, string gloss)
                : this(image, caption, null, speaker, line, gloss) { }

            public Frame(string image, string caption, string soloCaption, string speaker, string line, string gloss)
            {
                Image = image; Caption = caption; SoloCaption = soloCaption; Speaker = speaker; Line = line; Gloss = gloss;
            }

            public string CaptionFor(bool solo) => solo && SoloCaption != null ? SoloCaption : Caption;

            public bool IsTitleCard => string.IsNullOrEmpty(Image);
        }

        public const string ImageFolder = "Story/";
        public const string Title = "HELMET HUSTLE", Subtitle = "Campus Chaos";

        // Played once at the start of every match, in the lobby before round 1, so it never uses round time.
        public static readonly Frame[] Intro =
        {
            new Frame("intro_cafe", "A sidewalk café, this morning. Business is slow and the rent is due.",
                "Đại Ca (on the phone)",
                "Alô? Mũ bảo hiểm, áo mưa, gương chiếu hậu… lấy liền trong hôm nay hả? Được! Có liền, có liền!",
                "Hello? Helmets, raincoats, side mirrors… today? Sure! Coming right up!"),
            new Frame("intro_crew", "Đại Ca gathers his crew and hands out the Item List and some pocket money.",
                "Đại Ca",
                "Đứa nào giao đủ hàng, nhiều tiền nhất thì sẽ được thưởng!",
                "Whoever delivers the full order with the most value gets a reward!"),
            new Frame("intro_campus", "The campus parking lot. Chú Bảo Vệ and two other guards patrol between the rows of motorbikes.",
                "Chú Bảo Vệ",
                "Hai mươi năm giữ xe, chưa đứa nào trộm được của chú!",
                "Twenty years guarding this lot, and nobody has ever stolen from me!"),
            new Frame("", "Ready up in the lobby. The {0}-second clock starts when the round does.",
                "Solo Practice. The {0}-second clock starts as soon as you close this.",
                "Đại Ca",
                "{0} giây thôi đó. Đồ còn trong balo là không tính!",
                "{0} seconds. Anything still in your backpack doesn't count!"),
        };

        // Fills {0} in a frame's text with the round length from HustleConfig.
        public static string WithRoundSeconds(string text, float roundSeconds) =>
            string.IsNullOrEmpty(text) ? "" : text.Replace("{0}", roundSeconds.ToString("0", CultureInfo.InvariantCulture));

        public static string ProgressText(int frame, int count) => count <= 0 ? "" : $"{frame + 1} / {count}";

        // Solo Practice has no lobby: closing the intro starts the round.
        public static string NextButtonText(int frame, int count, bool solo = false) =>
            frame < count - 1 ? "Next  (Space)" : solo ? "Start the round" : "To the lobby";
    }
}
