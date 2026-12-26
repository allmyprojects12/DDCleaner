using System.Text.Json;
using DeepCleaner.Core.Models;

namespace DeepCleaner.Core.Rules;

/// <summary>
/// íÍãøá ÍÒã ÇáŞæÇÚÏ ãä ãÌáÏ rules/ — ßá ãáİ JSON åæ ãÕİæİÉ ŞæÇÚÏ.
/// ÇáŞæÇÚÏ ÊÕÑíÍíÉ æŞÇÈáÉ ááÊÍÏíË Ïæä ÅÚÇÏÉ ÈäÇÁ ÇáÈÑäÇãÌ.
/// </summary>
public static class RulesEngine
{
    private static readonly JsonSerializerOptions Options = new()
    {
        PropertyNameCaseInsensitive = true,
        ReadCommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static List<CleanupRule> LoadFromDirectory(string rulesDirectory)
    {
        if (!Directory.Exists(rulesDirectory))
            throw new DirectoryNotFoundException($"ãÌáÏ ÇáŞæÇÚÏ ÛíÑ ãæÌæÏ: {rulesDirectory}");

        var rules = new List<CleanupRule>();
        var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        foreach (var file in Directory.EnumerateFiles(rulesDirectory, "*.json")
                     .OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            List<CleanupRule>? pack;
            try
            {
                pack = JsonSerializer.Deserialize<List<CleanupRule>>(File.ReadAllText(file), Options);
            }
            catch (JsonException ex)
            {
                throw new InvalidDataException($"ãáİ ŞæÇÚÏ ÛíÑ ÕÇáÍ: {file} — {ex.Message}", ex);
            }

            if (pack is null)
                throw new InvalidDataException($"ãáİ ŞæÇÚÏ İÇÑÛ: {file}");

            foreach (var rule in pack)
            {
                if (!seenIds.Add(rule.Id))
                    throw new InvalidDataException($"ãÚÑøİ ŞÇÚÏÉ ãßÑÑ '{rule.Id}' İí {file}");

                if (rule.Targets.Count == 0)
                    throw new InvalidDataException($"ÇáŞÇÚÏÉ '{rule.Id}' áÇ ÊÍÊæí Úáì ÃåÏÇİ");

                rules.Add(rule);
            }
        }

        return rules;
    }
}
