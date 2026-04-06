namespace Pluralit.StressTests.Helpers;

public static class TestFileGenerator
{
    private static readonly string[] Words =
    [
        "the", "be", "to", "of", "and", "a", "in", "that", "have", "it",
        "for", "not", "on", "with", "he", "as", "you", "do", "at", "this",
        "but", "his", "by", "from", "they", "we", "say", "her", "she", "or",
        "an", "will", "my", "one", "all", "would", "there", "their", "what",
        "so", "up", "out", "if", "about", "who", "get", "which", "go", "me",
        "when", "make", "can", "like", "time", "no", "just", "him", "know",
        "take", "people", "into", "year", "your", "good", "some", "could",
        "them", "see", "other", "than", "then", "now", "look", "only", "come",
        "its", "over", "think", "also", "back", "after", "use", "two", "how",
        "our", "work", "first", "well", "way", "even", "new", "want", "because",
        "any", "these", "give", "day", "most", "system", "processing", "document",
        "analysis", "performance", "algorithm", "concurrent", "parallel", "thread",
        "memory", "buffer", "stream", "pipeline", "architecture", "scalable"
    ];

    private static readonly Random Rng = new(42); // Fixed seed for reproducibility

    public static string GenerateFile(long targetSizeBytes, string directory, string fileName)
    {
        var path = Path.Combine(directory, fileName);
        using var writer = new StreamWriter(path);

        long written = 0;
        var wordsInLine = 0;

        while (written < targetSizeBytes)
        {
            var word = Words[Rng.Next(Words.Length)];
            writer.Write(word);
            written += word.Length;
            wordsInLine++;

            if (wordsInLine >= 15)
            {
                writer.WriteLine();
                written += Environment.NewLine.Length;
                wordsInLine = 0;
            }
            else
            {
                writer.Write(' ');
                written++;
            }
        }

        writer.Flush();
        return path;
    }

    public static string CreateTempDirectory()
    {
        var dir = Path.Combine(Path.GetTempPath(), $"pluralit_stress_{Guid.NewGuid():N}");
        Directory.CreateDirectory(dir);
        return dir;
    }
}
