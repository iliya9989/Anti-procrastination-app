using static FocusRocket.App.Scene.Pixels;

namespace FocusRocket.App.Scene;

/// <summary>Ten small pictures for the lists and a few for buttons, 16 × 16 pixels.</summary>
public static class Icons
{
    public const int Size = 16;
    public static readonly IReadOnlyList<string> Names = ["rocket", "astronaut", "satellite", "ufo", "telescope", "comet", "star", "earth", "moon", "saturn"];
    /// <summary>A trash can with the ring of Saturn.</summary>
    public const string Bin = "bin";

    static readonly Dictionary<char, uint> Palette = new()
    {
        ['w'] = Rgb("#fff3df"), ['l'] = Rgb("#f0cfae"), ['g'] = Rgb("#b98a86"), ['k'] = Rgb("#4a2c50"), ['r'] = Rgb("#ff7a59"), ['R'] = Rgb("#c4494c"), ['p'] = Rgb("#ffb08a"), ['y'] = Rgb("#ffd27a"), ['o'] = Rgb("#f29a4f"),
        ['b'] = Rgb("#5fb8ad"), ['B'] = Rgb("#24666b"), ['c'] = Rgb("#ffffff"), ['s'] = Rgb("#a9a3bd"), ['S'] = Rgb("#6f6689"), ['n'] = Rgb("#3f7fb8"), ['N'] = Rgb("#25507f"), ['t'] = Rgb("#a5e3d3"),
    };

    static readonly Dictionary<string, string[]> Drawn = new()
    {
        [Bin] =
        [
            "......wwll......",
            ".....w....l.....",
            "..wwwwwwwwwwll..",
            "..llllllllllgg..",
            "................",
            "...wwwwwwwwll...",
            "...wgwwgwwgll...",
            "...wgwwgwwgll...",
            "yyywgwwgwwgllyyy",
            "yoowgwwgwwgllooy",
            ".yyyyyyyyyyyyyy.",
            "...oooooooooo...",
            "...wgwwgwwgll...",
            "...wgwwgwwgll...",
            "...wwwwwwwwll...",
            "....llllllgg....",
        ],
        ["rocket"] =
        [
            ".......rr.......",
            "......prrR......",
            ".....pprrRR.....",
            ".....wwwwll.....",
            "....wwwwwwll....",
            "....wwBBBBll....",
            "....wBbctbBl....",
            "....wBbbtbBl....",
            "....wwBBBBll....",
            "...rwwwwwwllR...",
            "..rrwwwwwwllRR..",
            ".rrrwwwwwwllRRR.",
            ".rr.gggggggg.RR.",
            ".r...oyccyo...R.",
            "......oyyo......",
            ".......oo.......",
        ],
        ["astronaut"] =
        [
            "................",
            ".....wwwwww.....",
            "...wwwwwwwwll...",
            "..wwwggggggwll..",
            "..wwgNNNNNNgll..",
            ".wwgNcnnnnNNgll.",
            ".wwgNcnnnNNNgll.",
            "RwwgNnnnNNNNgllR",
            "RwwgNnnNNNNNgllR",
            ".wwwgNNNNNNgwll.",
            ".wwwwggggggwwll.",
            "..wwwwwwwwwwll..",
            "...llllllllll...",
            "..wwwwyyyywwll..",
            ".wwrwwwwwwwwRll.",
            ".wwrwwbbrrwwRll.",
        ],
        ["satellite"] =
        [
            "................",
            ".........w......",
            "........lwl.....",
            ".......lwwwl....",
            "nnnn....lgl.nnnn",
            "ncnnN...yy.nncnn",
            "nnnnN.wwwwlnnnnN",
            "nnnnNgwwwllgnnnN",
            "nncnNgwRRllgncnN",
            "nnnnN.wRRllnnnnN",
            "nnnnN.wwwllnnnnN",
            "NNNN..gggg..NNNN",
            ".......yy.......",
            "......y..y......",
            ".......y........",
            "................",
        ],
        ["ufo"] =
        [
            "................",
            "......tttt......",
            ".....tcctbb.....",
            "....tcctttbb....",
            "....tctttbbb....",
            "...ssssssssss...",
            ".sswwssssssssSS.",
            "swwysswyyswssySS",
            "ssysssyyyysssySS",
            ".SSSSSSSSSSSSSS.",
            "...kSSSSSSSSk...",
            ".....y.yy.y.....",
            "....yy.yy.yy....",
            "....y..yy..y....",
            "...yy..yy..yy...",
            "................",
        ],
        ["telescope"] =
        [
            "................",
            "...........oyy..",
            ".........lloyyy.",
            ".......wwllgoyy.",
            ".....wwwwllggoo.",
            "...wwwwllllgg...",
            ".srwwlllggg.....",
            ".ssRllgg........",
            "..ss.gSSg.......",
            "......SS........",
            ".....sSSs.......",
            ".....s.S.s......",
            "....ss.S.ss.....",
            "....s..S..s.....",
            "...ss..S..ss....",
            "...s...S...s....",
        ],
        ["comet"] =
        [
            "..............y.",
            "...........y.yo.",
            ".........yo.oo..",
            ".......yyo.oo.r.",
            "......yyooor.r..",
            ".....yyooorrr...",
            "....yyyoorrr.R..",
            "..ttccyoorr.R...",
            ".ttccccyor.R....",
            ".tccccccyor.....",
            "tbccccccyr......",
            "tbtccccty.......",
            ".bttcctt........",
            ".Bbttttb........",
            "..BBbbB.........",
            "................",
        ],
        ["star"] =
        [
            ".......yy.......",
            ".......yy.......",
            "......yccy......",
            "......yccy......",
            ".....yyccyo.....",
            "yyyyyycccyoooooo",
            ".yycccccccyyyoo.",
            "..yycccccyyyoo..",
            "...yycccyyyoo...",
            "....ycccyyyo....",
            "....yccyyyyo....",
            "...yyccyyyyoo...",
            "...yyyyooyyoo...",
            "..yyyoo..oyyoo..",
            "..yoo......ooo..",
            ".oo..........oo.",
        ],
    };

    static readonly Dictionary<string, Sprite> Ready = [];

    static Sprite Planet(string name) { var c = new Canvas(Size, Size); Bodies.Small(name, name == "saturn" ? 4 : 7)!(c, Size / 2, Size / 2, 0); return new(Size, Size, c.Data); }

    /// <summary>An unknown name shows the rocket: the file with the lists may come from a newer version.</summary>
    public static Sprite Get(string name)
    {
        if (!Names.Contains(name) && name != Bin) name = Names[0];
        lock (Ready) return Ready.TryGetValue(name, out var s) ? s : Ready[name] = Drawn.TryGetValue(name, out var rows) ? FromRows(rows, Palette) : Planet(name);
    }
}
