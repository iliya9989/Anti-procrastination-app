using System.Collections.Concurrent;
using static FocusRocket.App.Scene.Pixels;

namespace FocusRocket.App.Scene;

/// <summary>Small pictures of the places and meetings of the route, 11 × 11 pixels, and the circles they stand in.</summary>
public static class Signs
{
    public const int Size = 11, Radius = 7;

    static readonly Dictionary<string, string[]> Drawn = new()
    {
        ["space"] = ["...........", "...c.......", "........l..", ".l.........", "......c....", "...tttt....", ".ttbbbbtt..", "tbbBBBBbbt.", "bBBBBBBBBbb", ".BBNNNNBB..", "..NNNNNN..."],
        ["iss"] = ["nn.nn.nn.nn", "nn.nn.nn.nn", "NN.NN.NN.NN", "..ggggggg..", "....wwl....", "llgwwwwlgll", "....wwl....", "..ggggggg..", "nn.nn.nn.nn", "nn.nn.nn.nn", "NN.NN.NN.NN"],
        ["belt"] = ["...........", ".l......lg.", ".g..lll..k.", "...lwllg...", "..lwlllgg..", "..llgllgk..", "..lllggkk..", "...ggkkk.lg", ".lg..k...gk", ".gk........", "......lg..."],
        ["proxima"] = [".....r.....", ".....r.....", "...RrrrR...", "..RroyorR..", "..royyyor..", "rrryycyyrrr", "..royyyor..", "..RroyorR..", "...RrrrR...", ".....r.....", ".....r....."],
        ["border"] = ["....bbbb...", "..bb....bb.", ".b........b", ".b...y....b", "b...yyy....", "b..yycyy...", "b...yyy....", ".b...y....b", ".b........b", "..bb....bb.", "....bbbb..."],
        ["satellites"] = [".........y.", "nnn.....y..", "ncnn...y...", "nnnNgwwl...", ".NNgwwwwl..", "...wwyywl..", "..lwwwwgNN.", "...lwwgNnnn", "...y..lnncn", "..y.....nnn", ".y........."],
        ["webb"] = ["....yyy....", "..yyoyoyy..", ".yoyyyyyoy.", ".yyyoyoyyy.", ".yoyyyyyoy.", "..yyoyoyy..", "....yyy....", "v....g....v", "vvvvvvvvvvv", ".kvvvvvvvk.", "..kkkkkkk.."],
        ["comet"] = [".........tt", ".......ttb.", ".....ttbb..", "...ttbbB...", "..ccwbB....", ".cwwwtB....", ".cwwwt.....", ".ccwct.....", "..tcc......", "...........", "..........."],
        ["flare"] = [".....y.....", ".y...y...y.", "..y.yyy.y..", "...yyoyy...", "..yyoroyy..", "yyyorcroyyy", "..yyoroyy..", "...yyoyy...", "..y.yyy.y..", ".y...y...y.", ".....y....."],
        ["phobos"] = ["...llg.....", "..lwllgk...", ".lwlgllgk..", ".llglllgk..", ".lllkglgk..", "..lglggk...", "...ggkk....", "........lg.", ".......llgk", ".......lggk", "........kk."],
        ["meteors"] = [".........cy", "........yo.", "..cy...or..", ".yo...oR...", "or...r.....", "R...R......", "........cy.", ".....c.yo..", "....yoor...", "...or.R....", "..rR......."],
        ["ceres"] = ["...llllg...", "..lwllggk..", ".lwllllggk.", "llllgclggkk", "lllllccggkk", "llgllllggkk", "lllllgggkkk", ".llgllggkk.", ".glllgggkk.", "..ggggkkk..", "...kkkkk..."],
        ["counter"] = ["rr.........", ".oor.......", "..yoor.....", "...yoyR....", "....yyccw..", "....ywwwwc.", "....owwwwc.", "....ocwwcc.", ".....occc..", "...........", "..........."],
        ["trojans"] = ["...ll......", "..lllg.....", "..llggk....", "...gkk.lll.", "......lwllg", "......lllgk", ".ll....ggk.", "lwlg.......", "llggk..lg..", ".gkk..llgk.", ".......gk.."],
        ["galilean"] = ["..yyyy.....", ".yyoyyy....", "yyyyyryo...", "yoyyyyyo...", "yyyryyoo...", "yyoyyyoo...", ".yyyooo.ww.", "..ooo..wwwl", "......wwowl", "......woowl", ".......wll."],
        ["ice"] = [".....cc....", "....ctbb...", "...cttbbB..", "..cttbbbB..", ".cttbtbbbB.", ".ttbbbtbbB.", ".tbtbbbbBB.", "..bbbbbBBB.", "..BbbbBBB..", "...BBBBB...", "..........."],
        ["leonids"] = ["..c......y.", ".y.....c...", "y.....y....", ".....y..c..", "..c....y...", ".y....y....", "y..c......c", "..y....c.y.", ".y....y.y..", ".....y.....", "..........."],
        ["titan"] = ["...oooooo..", "..oyyyyyoo.", ".oyccyyyyoo", ".oycyyyyyoo", "oyyyyyyyooR", "oyyyyyyoooR", ".oyyyyooooR", ".ooyyoooRR.", "..ooooooR..", "...oRRRR...", "..........."],
        ["chandra"] = ["...........", ".nN.....nN.", ".Nn.....Nn.", "...ssssss..", "kKswwwwwwy.", "KKsSSSSSSo.", "...DDDDDD..", ".nN.....nN.", ".Nn.....Nn.", "...........", "..........."],
        ["turtles"] = ["...........", "...sstts...", "..stttbbs..", ".sEEettbs..", ".sEKEttbs..", ".sEEEttyyo.", "..sEEyoyoO.", "...yoyoyoO.", "...oyoyoOO.", "...EE...EE.", "..........."],
        ["apollo"] = ["...........", "....sss....", "...swwwS...", "...wKwKS...", "...swwSS...", "..yoyoyoO..", "..oyoyoOO..", "..yoyoyoO..", "..S..o..S..", ".SS.....SS.", "..........."],
        ["bennu"] = ["......nSn..", ".......s...", "....ll.S...", "...llllg...", "..lllglgg..", ".lllllllgk.", ".glllgllgk.", "..gllllgk..", "...gggkk...", "....kk.....", "..........."],
        ["sail"] = [".....s.....", "....sws....", "...swwls...", "..swwwlls..", ".swwwwllls.", "sSSSyoSSSSs", ".slllgggks.", "..sllggks..", "...slgks...", "....sks....", ".....s....."],
        ["roadster"] = ["...........", "...........", ".....ww....", "..s.wKKw...", "..R.wwwwr..", ".rrrRwwrrr.", "rrrrrrrrrry", "RkkRRRRkkRR", ".ksk..ksk..", "..k....k...", "..........."],
        ["rover"] = ["...........", "..sss...y..", "..KbS...s..", "...S.nNnN..", "..wwwwwNn..", ".sswwwwwSS.", "..S..S..S..", ".kk.kk.kk..", ".sk.sk.sk..", ".kk.kk.kk..", "..........."],
        ["helicopter"] = [".....y.....", "....nNn....", ".wwwwSsss..", ".....S.....", "..sssSwwww.", ".....S.....", "...yoooO...", "...oKKoO...", "..s.s.s.s..", ".s..s.s..s.", "..........."],
        ["dawn"] = ["...........", ".....s.....", "....sws....", ".Nn.yoO.Nn.", ".nNSoyOSnN.", ".Nn.yoO.Nn.", "....SSD....", ".....t.....", "....ttb....", ".....b.....", ".....B....."],
        ["vesta"] = ["...........", "....llll...", "..llwlllg..", ".lwlllllgk.", ".lllglllgk.", ".llllllggk.", ".glllgggkk.", "..glcgkkk..", "...lcggk...", "...........", "..........."],
        ["psyche"] = ["...........", "....sss....", "..sscwsS...", ".swccssSS..", ".sswysSSD..", "..sssoSSDD.", "..SssSSSDD.", "...SSSSDD..", "....SDDD...", "...........", "..........."],
        ["pioneer"] = [".....w.....", "....s.S....", "..swwwwSS..", ".swwwllwSS.", "..sswwwSS..", "....SSS....", "....yoO....", "..SS.S.SS..", ".oS..S...S.", ".....y.....", "..........."],
        ["lucy"] = ["...........", "...........", ".nNn...nNn.", "nNnNn.nNnNn", "NnSnNwNnSnN", "nNnNnynNnNn", ".nNn.o.nNn.", ".....S.....", "...........", "...........", "..........."],
        ["pearls"] = [".cc........", ".cyo.......", "..oycc.....", "....cyo....", ".....oycc..", ".......cyo.", "........oyc", ".........oo", "...........", "...........", "..........."],
        ["voyager"] = [".....w.....", "...s.w.S...", "..swwwwwS..", ".swwwllwwS.", "..sswwwSS..", "....SSS....", ".ss.yoO.sS.", "...soyOS...", "..kk...SS..", ".kk.....S..", "..........."],
        ["cassini"] = [".....w.....", "...s.w.S...", "..swwwwSS..", "...sswSS...", "....yoO....", ".ssSoyOSsS.", "....yoO.S..", "....oyO....", "...SSSSS...", "....k.k....", "..........."],
        ["chariklo"] = ["...........", "........yy.", "...lll...yo", "..lwllg..yo", ".lwllllgoo.", ".llllggyo..", "..lyyyoggk.", ".yoogggkk..", "yo..kkk....", ".yy........", "..........."],
        ["newhorizons"] = [".....w.....", "....s.S....", "..swwwwSS..", ".swwwllwSS.", "..sswwSSS..", "....SS.....", "..yoyoyO...", ".yoyoyoOkk.", "..oyoyoOkk.", "...oOOO....", "..........."],
        ["halley"] = ["...........", "..........y", "........yyo", "......yyoo.", "....yyooR..", "..ccyooR...", ".cwwcoR....", ".cwwcR.....", "..cc.......", "...........", "..........."],
        ["eris"] = ["...........", "....ccw....", "..ccwwwl...", ".ccwwwwll..", ".cwwwwwlg..", ".wwwwwllg..", ".wwwwllgg..", "..wwllgg...", "...llgg.lg.", "........gk.", "..........."],
        ["oumuamua"] = ["...........", "........ao.", ".......aoR.", "......arRR.", "....aarRR..", "...arrRq...", "..arrRRq...", ".arrRqq....", ".oRRq......", "..qq.......", "..........."],
        // behind the nearest star
        ["sirius"] = [".....b.....", ".....t.....", "..n..c..n..", "...btctb...", "...tccct...", "btccccccctb", "...tccct...", "...btctb...", "..n..c..n..", ".....t.....", ".....b....."],
        ["trappist"] = ["...........", "..........g", ".rr......k.", "rooR...l...", "oyyrR.....b", "yccor.n.l..", "oyyrR......", "rooR....g..", ".rr..l.....", "...........", "..........."],
        ["pleiades"] = [".....b.....", "...n.......", ".....c..n..", ".c..nbn....", "nbn..n...c.", ".n......bcb", "...c.....n.", "..bcb..c...", "...n..ncn..", ".......n...", "..........."],
        ["orion"] = ["...VVv.....", "..VRrrvV...", ".VRraarRV..", ".RraccarrV.", "VraccccarR.", "VRracccaarV", ".VRraacarR.", "..VRrraarV.", "...VRRrrV..", ".....VVV...", "..........."],
        ["center"] = ["...........", "....yyy....", "..yoooooy..", ".yoKKKKKoy.", ".oKKKKKKKo.", "ycccccccccy", "oyyyyyyyyyo", ".oKKKKKKKo.", "..ooKKKoo..", "....ooo....", "..........."],
        ["andromeda"] = ["...........", "........nn.", "......nvvn.", "....nvwlvn.", "...nvwcwvn.", "..nvlwwlvn.", ".nvwcwvn...", ".nvlwvn....", ".nvvn......", ".nn........", "..........."],
        ["edge"] = ["...nNbn....", "..nbynBbn..", ".NnbrynNbn.", ".bynNbnyrbN", "nbnbnyobnNb", "NyrnbNnbybn", "bnNbnynNbnb", ".nbyrbNbnN.", ".NnbnNbyon.", "..nNbynNb..", "....bnN...."],
        ["alphacen"] = ["...........", "...oyyo....", "..oyccyo...", "..yccccy...", "..oyccyo...", "...oyyo.rr.", ".......raar", ".......raar", "........rr.", "...........", "..........."],
        ["barnard"] = ["...........", "r..........", ".rR........", "..RrR......", "...RrooR...", "....roayoR.", "....oayyaR.", "....royaoR.", ".....RooR..", "...........", "..........."],
        ["luhman"] = ["...........", "..qRRq.....", ".qRrRRq....", ".RRqqRR....", ".rRrRRq....", ".qRqqRq....", "..qRRq.qq..", "......qRRq.", "......RqqR.", "......qRRq.", ".......qq.."],
        ["tauceti"] = [".........y.", "..s.....y..", ".sws...y...", ".swws.s....", ".swwwsw....", "..swwwws...", "...sswwws..", ".....sSs...", ".....SkS...", "....SkkkS..", "...ggggggg."],
        ["vega"] = [".....n.....", ".....b.....", ".n...t...n.", "...tccct...", "..tccccct..", "nbtccccctbn", "..tccccct..", "...tccct...", ".n...t...n.", ".....b.....", ".....n....."],
        ["arcturus"] = ["....ooo....", "..oyyyyyo..", ".oyyyyccyo.", ".oyyyyccyO.", "oyyyyyyyyoO", "oyyyyyyyooO", "oyyyyyyyoOO", ".oyyyyyooO.", ".ooyyyooOO.", "..OoooOOO..", "....OOO...."],
        ["glass"] = ["t...NNNn...", ".t.Nnnnbn..", "..tNntnnbn.", ".NnnntnnbbN", ".NnnnntnnbN", ".NNnnnntnnN", ".NNNnnnntnN", "..NNNnnnnt.", "...NNNNNn.t", ".....NNN...", "..........."],
        ["radio"] = [".......b...", "....b...b..", ".b...b...b.", "..b...b..b.", "y..b..b...b", "cy.b...b..b", "y..b..b...b", "..b...b..b.", ".b...b...b.", "....b...b..", ".......b..."],
        ["canopus"] = ["ss.......ss", "s....y....s", ".....w.....", "...ywcwy...", "....ccc....", ".ywcccccwy.", "....ccc....", "...ywcwy...", ".....w.....", "s....y....s", "ss.......ss"],
        ["polaris"] = ["...vvvvv...", ".vv.....vv.", ".v..vvv..v.", "v..v...v..v", "v.v..w..v.v", "v.v.wcw...v", "v.v..w..v.v", "v..v...v..v", ".v..vvv..v.", ".vv.....vv.", "...vvvvv..."],
        ["betelgeuse"] = ["...rRrrR...", ".RrrrorrrR.", ".Rrroyoorr.", "RrrooyyyorR", "Rrroyyyyorr", "RRrooyyyoor", "qRrrooyoorR", ".Rrrrooorr.", ".qRRrrrrrR.", "..qRRrrRR..", "....qqq...."],
        ["rigel"] = [".....n.....", ".n...b...n.", "..b.btb.b..", "...btctb...", "..btccctb..", "nbtccccctbn", "..btccctb..", "...btctb...", "..b.btb.b..", ".n...b...n.", ".....n....."],
        ["horsehead"] = ["RrrrarrrrrR", "rrrraKarrrr", "rrraKKKarrr", "raaKKKKKarr", "aKKKKKKKKrr", "aKKKaKKKKar", "raaarKKKKKr", "rrrraKKKKKr", "rrraKKKKKKa", "RraKKKKKKKK", "KKKKKKKKKKK"],
        ["crab"] = ["...........", "...o.rr....", ".r.oyor.o..", ".orybtyroR.", "rroybbtyor.", ".orbtcbyorr", "r.oybbtyro.", ".rroytyor..", "..r.oyor.R.", "....rr.o...", "..........."],
        ["pillars"] = ["..ya.......", ".Oaao......", ".kOoO..a...", "..OoOyOay..", ".kOOooOoO..", ".kOoOokOoO.", ".kOOoOOOoOo", ".kOOOoOOoOO", "kOOOOoOOOoO", "kkOOOOOOOOO", "kkkOOOOOOOO"],
        ["omega"] = [".....l.....", "..l.y.l.y..", "...ylwyl...", ".lywcwcwyl.", "..lwcccwly.", ".ywcccccwl.", ".ylwcccwyl.", "..ywcwcwl..", ".l.lywyl.y.", "...l.y.l...", ".....l....."],
        ["arecibo"] = [".c.cc.c.cc.", "..n.....b..", "...n...b...", "....n.b....", ".....b.....", ".....r.....", "....rrr....", "...r.r.r...", "....r.r....", "y.oo.o.oo.y", "...vvvvv..."],
        ["clouds"] = ["...........", ".......nn..", "..n.nvvbn..", ".nvbvwwvbn.", "nvbwwcwwbvn", "nvwwcccwvbn", ".nvbwwwrvn.", "..nvbvrar..", "...nnvnr...", "...........", "..........."],
        ["loner"] = ["...........", ".......b...", ".......c...", ".....b.c.b.", "..n...ccc..", ".n..bcccccb", "n.n...ccc..", "..n..b.c.b.", ".n.....c...", "n......b...", "..........."],
        ["cousin"] = ["...........", ".....bn....", "..n.nbbn...", ".nbvwwbbn..", ".nvwwcwvb..", "..nbwwwvrn.", "...nvbwvbn.", "....nbvn...", "......n....", "...........", "..........."],
        ["quasar"] = [".........bt", "........bb.", ".......tb..", "..oo..ct...", ".oyyycco...", ".oycccccyo.", "...occyyyo.", "...tc..oo..", "..bt.......", ".bb........", "tb........."],
        ["web"] = ["c..n....n.c", ".n..n.n..n.", "..n..c..n..", "...n.n.n...", ".n..nc..n.n", "n.nn..n..c.", ".c....n.n.n", "n.n..n.n...", "...nc...n..", "..n..n...n.", ".c....n...c"],
        ["infants"] = ["...........", "..R........", ".RrR....r..", "..R....rar.", "....q...r..", "...qRq.....", "....q...R..", ".r.....RrR.", "rar.....R..", ".r...q.....", "..........."],
    };

    static readonly ConcurrentDictionary<string, Sprite> Ready = new();

    /// <summary>The picture of a stop of the route or of a meeting.</summary>
    public static Sprite Get(string key) => Ready.GetOrAdd(key, k =>
    {
        if (Drawn.TryGetValue(k, out var rows)) return FromRows(rows, Pictures.Palette);
        var c = new Canvas(Size, Size);
        Bodies.Small(k, k == "saturn" ? 3 : 5)?.Invoke(c, Size / 2, Size / 2, 0);
        return new(Size, Size, c.Data);
    });

    static readonly string[] Question = [".##.", "#..#", "...#", "..#.", ".#..", "....", ".#.."];

    /// <param name="ring">The edge of the circle; a closed one has the question mark in the same colour.</param>
    /// <param name="fill">The colour of the space around, a little lighter.</param>
    internal static void Draw(Canvas b, int cx, int cy, string? picture, uint ring, uint fill)
    {
        for (int y = -Radius; y <= Radius; y++) for (int x = -Radius; x <= Radius; x++)
        {
            int d = x * x + y * y;
            if (d <= 54) b.Set(cx + x, cy + y, d >= 40 ? ring : fill);
        }
        if (picture is not null) Put(b, Get(picture), cx - Size / 2, cy - Size / 2);
        else for (int y = 0; y < Question.Length; y++) for (int x = 0; x < 4; x++) if (Question[y][x] == '#') b.Set(cx - 1.5 + x, cy - 3 + y, ring);
    }
}
