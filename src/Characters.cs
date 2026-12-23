namespace PixelWorkers;

public static partial class Sprites
{
    /// <summary>
    /// Everyone who can stand in for a tool, by a name that goes into the settings file.
    /// A class of its own, because it needs the looks in the other file to be there first.
    /// </summary>
    static class Cast
    {
        public static readonly (string Id, string Name, Look Look)[] All =
        [
        ("robot", "로봇", Looks[0]), ("bear", "곰", Looks[1]), ("astronaut", "우주인", Looks[2]),

        New("cat", "고양이", 0xFFF2C25B, 0xFFFBE0A0, 0xFF6C7BD9, 0xFFFF6B6B, [
            ".h..........s.",
            ".hb........bs.",
            ".hqb......bqs.",
            "hbbbbbttbbbbbs",
            "hbbbbtbbtbbbbs",
            "hbFeEFFFFeEFbs",
            "hbFEEFFFFEEFbs",
            "hqqFFwnnwFFqqs",
            "hbbbbwwwwbbbbs",
            ".sssssssssstt."]),
        New("dog", "강아지", 0xFFD9A066, 0xFFE9BC88, 0xFF55B08A, 0xFF4F86D9, [
            "..hbbbbbbbbs..",
            ".hbbbbbbbbbbs.",
            "oobbbbwwbbbboo",
            "ooFeEFFFFeEFoo",
            "ooFEEFFFFEEFoo",
            "ooFFFwwwwFFFoo",
            "ooqqFwnnwFqqoo",
            ".oFFFwnnwFFFo.",
            "..bFFwwwwFFs..",
            "...ssssssss..."], ('o', 0xFF8A5A3C)),
        New("rabbit", "토끼", 0xFFF3EEF7, 0xFFFFFFFF, 0xFFF08CB0, 0xFF7CC8F0, [
            "..hb......bs..",
            "..hq......qs..",
            "..hq......qs..",
            "..hbb....bbs..",
            ".hbbbbbbbbbbs.",
            "hbFeEFFFFeEFbs",
            "hbFEEFFFFEEFbs",
            "hqqFFFnnFFFqqs",
            ".bbFFwwwwFFbs.",
            "..ssssssssss.."], ('n', 0xFFE8607F)),
        New("panda", "판다", 0xFFF4F4F8, 0xFF333A50, 0xFF5BB56B, 0xFF9BD65C, [
            ".ooo......ooo.",
            "ooooo....ooooo",
            ".ohbbbbbbbbso.",
            "hbbbbbbbbbbbbs",
            "hbFFFbbbbFFFbs",
            "hbFeEFbbFeEFbs",
            "hbFEEFbbFEEFbs",
            "hqqbbbnnbbbqqs",
            "hbbbbbbbbbbbbs",
            ".sssssssssstt."], ('o', 0xFF333A50), ('E', 0xFFFFFFFF)),
        New("fox", "여우", 0xFFF08A3C, 0xFFF59A50, 0xFF3F9E8F, 0xFFFFE066, [
            ".hb........bs.",
            ".hob......bos.",
            "hbbbb....bbbbs",
            "hbbbbbbbbbbbbs",
            "hbFeEFFFFeEFbs",
            "hbFEEFFFFEEFbs",
            "wwwFFFFFFFFwww",
            ".wwwwFnnFwwww.",
            "..wwwwnnwwww..",
            "....ssssss...."], ('o', 0xFF5A3440)),
        New("frog", "개구리", 0xFF6CC24A, 0xFF8AD964, 0xFFE0723C, 0xFFFFD04F, [
            "..hbbb..bbbs..",
            ".hbFFFbbFFFbs.",
            ".hFeEFbbFeEFs.",
            ".hFEEFbbFEEFs.",
            "hbbbbbbbbbbbbs",
            "hbbbbbbbbbbbbs",
            "hqqnbbbbbbnqqs",
            "hbbbnnnnnnbbbs",
            ".bwwwwwwwwwws.",
            "..ssssssssss.."], ('w', 0xFFE4F7B8)),
        New("penguin", "펭귄", 0xFF3E5688, 0xFFF6F8FF, 0xFFF0F4FF, 0xFFFF6B6B, [
            "...hbbbbbbs...",
            "..hbbbbbbbbs..",
            ".hbbbbbbbbbbs.",
            ".bbFFFbbFFFbs.",
            ".bFeEFFFFeEFs.",
            ".bFEEFFFFEEFs.",
            ".bFFFooooFFFs.",
            ".bqqFFooFFqqs.",
            ".bbFFFFFFFFbs.",
            "..ssssssssss.."], ('o', 0xFFFF9F2E)),
        New("chick", "병아리", 0xFFFFD84A, 0xFFFFE270, 0xFFFFF0B0, 0xFF5BB5E8, [
            "......ab......",
            ".....abb......",
            "...hbbbbbbs...",
            "..hbbbbbbbbs..",
            ".hbbbbbbbbbbs.",
            ".bFeEFFFFeEFs.",
            ".bFEEFooFEEFs.",
            ".qqFFooooFFqq.",
            ".bbbbbbbbbbbs.",
            "..ssssssssss.."], ('o', 0xFFFF8A3D), ('a', 0xFFFFA63D)),
        New("pig", "돼지", 0xFFFFB3C1, 0xFFFFC2CE, 0xFF7FA9E8, 0xFF9BD65C, [
            ".hbb......bbs.",
            ".hqbb....bbqs.",
            ".hbbbbbbbbbbs.",
            "hbbbbbbbbbbbbs",
            "hbFeEFFFFeEFbs",
            "hbFEEFFFFEEFbs",
            "hbbFqqqqqqFbbs",
            "hbbFqnqqnqFbbs",
            "hbbFqqqqqqFbbs",
            ".sssssssssstt."], ('q', 0xFFF283A0), ('n', 0xFFA8405F)),
        New("cow", "젖소", 0xFFF5F2EE, 0xFFFFFFFF, 0xFFE05A5A, 0xFFFFD04F, [
            ".aa........aa.",
            "..hbbbbbbbbs..",
            "oohbbbbbooosoo",
            ".ohbbbbboooso.",
            ".hFeEFFFFeEFs.",
            ".hFEEFFFFEEFs.",
            ".hbqqqqqqqqbs.",
            ".bqqnqqqqnqqs.",
            ".bqqqqqqqqqqs.",
            "..ssssssssss.."], ('o', 0xFF4A3F4F), ('a', 0xFFE8C98A), ('n', 0xFFA8506A)),
        New("koala", "코알라", 0xFFA7B1C6, 0xFFB9C2D4, 0xFF8FCB6B, 0xFFFFA85C, [
            "hbbb......bbbs",
            "hqqbbbbbbbbqqs",
            "hqqbbbbbbbbqqs",
            ".hbbbbbbbbbbs.",
            ".hFeEFnnFeEFs.",
            ".hFEEFnnFEEFs.",
            ".hqqFFnnFFqqs.",
            ".bbFFFnnFFFbs.",
            "..bbFFFFFFbs..",
            "...ssssssss..."]),
        New("lion", "사자", 0xFFF6C25A, 0xFFFAD27C, 0xFF5E8FE0, 0xFFE85D5D, [
            "..oooooooooo..",
            ".oooooooooooo.",
            "ooohbbbbbbsooo",
            "oohbbbbbbbbsoo",
            "ooFeEFFFFeEFoo",
            "ooFEEFFFFEEFoo",
            "ooqqFwnnwFqqoo",
            "oooFFwwwwFFooo",
            ".oooobwwboooo.",
            "..oooooooooo.."], ('o', 0xFFB5622E)),
        New("tiger", "호랑이", 0xFFF79A33, 0xFFFBAF58, 0xFF4B6FC4, 0xFF63D0B0, [
            ".hbb......bbs.",
            ".hobb....bbos.",
            "hbbbboooobbbbs",
            "hbbbbboobbbbbs",
            "obFeEFFFFeEFbo",
            "hbFEEFFFFEEFbs",
            "obbwwwnnwwwbbo",
            "hbbwwwnnwwwbbs",
            "obbbwwwwwwbbbo",
            ".sssssssssstt."], ('o', 0xFF4A2C30)),
        New("ghost", "유령", 0xFFEFF1FF, 0xFFEFF1FF, 0xFFD5DAF8, 0xFFB59CF5, [
            "....hbbbbs....",
            "..hbbbbbbbbs..",
            ".hbbbbbbbbbbs.",
            ".hbbbbbbbbbbs.",
            "hbFeEFFFFeEFbs",
            "hbFEEFFFFEEFbs",
            "hqqFFFnnFFFqqs",
            "hbbFFFnnFFFbbs",
            "hbbbbbbbbbbbbs",
            "ssbsssbbsssbss"], ('n', 0xFF6A5FA8)),
        New("alien", "외계인", 0xFF8FE36B, 0xFFA6EE86, 0xFF8C6BE0, 0xFFFF7AC0, [
            "..a........a..",
            "...b......b...",
            "...hbbbbbbs...",
            ".hbbbbbbbbbbs.",
            "hbEEEFFFFEEEbs",
            "hbEeEFFFFEeEbs",
            "hbbEEFFFFEEbbs",
            ".bbbbbbbbbbbs.",
            "..bbbnnnnbbs..",
            "....ssssss...."], ('a', 0xFFFFE066)),
        New("wizard", "마법사", 0xFFF3C9A5, 0xFFF3C9A5, 0xFF6A4FC8, 0xFFFFD04F, [
            "......oo......",
            ".....oooo.....",
            "....ooaooo....",
            "...oooooooo...",
            "oooooooooooooo",
            ".hFeEFFFFeEFs.",
            ".hFEEFFFFEEFs.",
            ".wqqFFnnFFqqw.",
            ".wwwwwwwwwwww.",
            "..wwwwwwwwww.."], ('o', 0xFF6A4FC8), ('a', 0xFFFFE066), ('w', 0xFFEEF0FA), ('n', 0xFFE0A080)),
        New("ninja", "닌자", 0xFF3D4766, 0xFFF3C9A5, 0xFF3D4766, 0xFFE8474F, [
            "..hbbbbbbbbs..",
            ".hbbbbbbbbbbs.",
            "hbbbbbbbbbbbbs",
            "aaaaaaaaaaaaaa",
            "hFFeEFFFFeEFFs",
            "hFFEEFFFFEEFFs",
            "hbbbbbbbbbbbbs",
            "hbbbbbbbbbbbbs",
            ".hbbbbbbbbbbs.",
            "..ssssssssss.."], ('a', 0xFFE8474F)),
        New("knight", "기사", 0xFFC3CCDD, 0xFF2B3350, 0xFF9FAAC4, 0xFF4F7FE0, [
            "......aaaa....",
            ".....aahbs....",
            "..hbbbbbbbbs..",
            ".hbbbbbbbbbbs.",
            "hbbbbbbbbbbbbs",
            "hFFeEFFFFeEFFs",
            "hFFEEFFFFEEFFs",
            "hbbbbhbbsbbbbs",
            "hbobobhsobobbs",
            ".sssssssssstt."], ('a', 0xFFF0525A), ('o', 0xFF5D6885), ('E', 0xFFFFE066)),
        New("pirate", "해적", 0xFFF0BE95, 0xFFF0BE95, 0xFFD9545C, 0xFFFFFFFF, [
            "...oooooooo...",
            ".oooowwwwoooo.",
            "oooooowwoooooo",
            "ohbbbbbbbbbbso",
            ".hFeEFFoooooo.",
            ".hFEEFFFoooFs.",
            ".hqqFFnnFoFqs.",
            ".hFFFFFFFFFFs.",
            "..xxxxxxxxxx..",
            "...xxxxxxxx..."], ('o', 0xFF2E3350), ('x', 0xFF8A4B32), ('w', 0xFFFFFFFF), ('n', 0xFFD9956E)),
        New("student", "학생", 0xFFF6CFAE, 0xFFF6CFAE, 0xFF4A5FA8, 0xFFE8474F, [
            "..oooooooooo..",
            ".oooooooooooo.",
            "oooooooooooooo",
            "ooooFFoooFFooo",
            "ooFeEFFFFeEFoo",
            "oFFEEFFFFEEFFo",
            ".FqqFFFFFFqqs.",
            ".FFFFFnnFFFFs.",
            "..FFFFFFFFFs..",
            "...ssssssss..."], ('o', 0xFF6B4232), ('n', 0xFFD9745E)),
        New("imp", "꼬마 악마", 0xFFE8505B, 0xFFF0666E, 0xFF4A3558, 0xFFFFB13D, [
            "aa..........aa",
            ".aa........aa.",
            "..hbbbbbbbbs..",
            ".hbbbbbbbbbbs.",
            "hbFeEFFFFeEFbs",
            "hbFEEFFFFEEFbs",
            "hqqFFFFFFFFqqs",
            "hbbFnwnnwnFbbs",
            ".bbbbnnnnbbbs.",
            "..ssssssssss.."], ('a', 0xFFFFE0A0), ('q', 0xFFFF9A7A)),
        New("slime", "슬라임", 0xFF5CC8F2, 0xFF7AD6F7, 0xFF8FE0FA, 0xFF3F9FE0, [
            "......hh......",
            ".....hbbs.....",
            "....hbbbbs....",
            "..hhbbbbbbbs..",
            ".hwbbbbbbbbbs.",
            "hwFeEFFFFeEFbs",
            "hbFEEFFFFEEFbs",
            "hqqFFFnnFFFqqs",
            "hbbbbbbbbbbbbs",
            ".sssssssssstt."]),
        New("mushroom", "버섯", 0xFFFBE8CC, 0xFFFBE8CC, 0xFF6FB868, 0xFFFFD04F, [
            "...aaaaaaaa...",
            ".aaawwaaaawwa.",
            "aaaawwaaaawwaa",
            "aawaaaawwaaaaa",
            "aaaaaaawwaaaaa",
            ".hFeEFFFFeEFs.",
            ".hFEEFFFFEEFs.",
            ".hqqFFnnFFqqs.",
            ".hFFFFFFFFFFs.",
            "..ssssssssss.."], ('a', 0xFFE84C50), ('w', 0xFFFFFFFF), ('n', 0xFFC98A6A)),
        New("pumpkin", "호박", 0xFFF58A2C, 0xFFF58A2C, 0xFF5A4478, 0xFF7CC552, [
            "......gg......",
            ".....gg.......",
            "..hbbsbbsbbs..",
            ".hbbbsbbsbbbs.",
            "hbFEFFFFFFEFbs",
            "hbEEEFFFFEEEbs",
            "hbbbbbnnbbbbbs",
            "hbnbnnnnnnbnbs",
            ".bbnnbnnbnnbs.",
            "..ssssssssss.."], ('g', 0xFF5E9E42), ('E', 0xFFFFE96B), ('n', 0xFFFFE96B)),
        ];
    }

    /// <summary>Highlights, shadows and limbs follow from the coat, so a character needs few colours of its own.</summary>
    static (string, string, Look) New(string id, string name, uint coat, uint face, uint clothes, uint scarf, string[] head, params (char, uint)[] own)
    {
        var pal = new Dictionary<char, uint>
        {
            ['b'] = coat, ['h'] = Shade(coat, .35), ['s'] = Shade(coat, -.25), ['t'] = Shade(coat, -.42), ['F'] = face,
            ['q'] = 0xFFFF9FB0, ['w'] = 0xFFFFF6E8, ['n'] = 0xFF4A2B3A, ['E'] = 0xFF2C2038, ['e'] = 0xFFFFFFFF,
        };
        foreach (var (letter, colour) in own) pal[letter] = colour;
        return (id, name, new Look(head, pal, clothes, coat, Shade(clothes, -.3), scarf, 0xFFFFE9A8, 0xFFFFFFFF));
    }

    // ---- who plays which tool
    static readonly Dictionary<Tool, string> Default = new() { [Tool.Codex] = "robot", [Tool.Claude] = "bear", [Tool.Antigravity] = "astronaut" };
    static Dictionary<Tool, string> _roles = new(Default);

    public static IReadOnlyList<(string Id, string Name)> Characters => field ??= [.. Cast.All.Select(c => (c.Id, c.Name))];

    public static string RoleOf(Tool t) => t switch { Tool.Gear => "gear", Tool.Mouse => "mouse", _ => _roles[t] };

    /// <summary>Takes the choices from the settings; anything unknown falls back to the usual character.</summary>
    public static void SetRoles(Dictionary<Tool, string> chosen) => _roles = Default.ToDictionary(d => d.Key,
        d => chosen.TryGetValue(d.Key, out var id) && Cast.All.Any(c => c.Id == id) ? id : d.Value);

    static Look Of(string who) => who == "mouse" ? Mouse : Cast.All.First(c => c.Id == who).Look;
}
