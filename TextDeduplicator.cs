namespace GameChatTranslator;

public sealed class TextDeduplicator
{
    private readonly Queue<string> _recent = new();
    private readonly int _maxHistory;
    private readonly double _similarityThreshold;

    public TextDeduplicator(int maxHistory = 30, double similarityThreshold = 0.82)
    {
        _maxHistory = maxHistory;
        _similarityThreshold = similarityThreshold;
    }

    /// <summary>
    /// 若文本与近期已处理的消息高度相似，则返回 false（视为重复）；否则记录并返回 true
    /// </summary>
    public bool TryAccept(string text)
    {
        string normalized = Normalize(text);
        if (normalized.Length < 2)
            return false;

        foreach (string prev in _recent)
        {
            if (Similarity(normalized, prev) >= _similarityThreshold)
                return false;
        }

        _recent.Enqueue(normalized);
        while (_recent.Count > _maxHistory)
            _recent.Dequeue();

        return true;
    }

    public void Clear() => _recent.Clear();

    private static string Normalize(string input)
    {
        return new string(input
            .Trim()
            .ToLowerInvariant()
            .Where(c => !char.IsWhiteSpace(c))
            .ToArray());
    }

    private static double Similarity(string a, string b)
    {
        if (a == b) return 1.0;
        int maxLen = Math.Max(a.Length, b.Length);
        if (maxLen == 0) return 1.0;
        int dist = LevenshteinDistance(a, b);
        return 1.0 - (double)dist / maxLen;
    }

    private static int LevenshteinDistance(string s, string t)
    {
        int n = s.Length;
        int m = t.Length;
        int[] prev = new int[m + 1];
        int[] curr = new int[m + 1];

        for (int j = 0; j <= m; j++)
            prev[j] = j;

        for (int i = 1; i <= n; i++)
        {
            curr[0] = i;
            for (int j = 1; j <= m; j++)
            {
                int cost = s[i - 1] == t[j - 1] ? 0 : 1;
                curr[j] = Math.Min(
                    Math.Min(curr[j - 1] + 1, prev[j] + 1),
                    prev[j - 1] + cost);
            }
            (prev, curr) = (curr, prev);
        }

        return prev[m];
    }
}
