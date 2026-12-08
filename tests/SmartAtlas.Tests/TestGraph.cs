namespace SmartAtlas.Tests;

/// <summary>
/// A small Atlas graph: S(29045) - A(1) - B(2) - C(3) - D(4); J(6) icon-only next to S; P(7) next to A grants one point;
/// E(5) is on the graph with no links; X(9) is not on the graph at all.
/// </summary>
internal static class TestGraph
{
    public const ushort S = 29045, A = 1, B = 2, C = 3, D = 4, E = 5, J = 6, P = 7, X = 9;

    public static AtlasGraphView Build()
    {
        var links = new Dictionary<ushort, HashSet<ushort>>();
        void Link(ushort a, ushort b)
        {
            (links.TryGetValue(a, out var la) ? la : links[a] = []).Add(b);
            (links.TryGetValue(b, out var lb) ? lb : links[b] = []).Add(a);
        }
        Link(S, A); Link(A, B); Link(B, C); Link(C, D); Link(S, J); Link(A, P);
        links[E] = [];
        var info = new Dictionary<ushort, AtlasNodeInfo>
        {
            [S] = new(false, 0), [A] = new(false, 0), [B] = new(false, 0), [C] = new(false, 0), [D] = new(false, 0),
            [E] = new(false, 0), [J] = new(true, 0), [P] = new(false, 1),
        };
        return new AtlasGraphView(links, S, id => info.TryGetValue(id, out var n) ? n : null);
    }

    public static PlanRequest Request(ushort[] current, ushort[] imported, int preset = 0, bool unlocked = true,
        int points = 10, int extraSpent = 0, bool validPart = false, int maxNodes = 300) =>
        new(preset, current, imported, unlocked, points, extraSpent, validPart, maxNodes);
}
