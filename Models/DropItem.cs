using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace CaseBattleHelper.Models;

public sealed class DropItem
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public double Price { get; set; }
    public string Image { get; set; } = "";
    public string Rarity { get; set; } = "";
    public string CaseTitle { get; set; } = "";
    public double CasePrice { get; set; }
    public int CaseId { get; set; }
    public string User { get; set; } = "";
    public double Multiplier { get; set; }
    public double Timestamp { get; set; }

    private const string CdnBaseUrl = "https://cdn6.gamecontent.io/";
    private const string CdnSkinBase = "https://cdn6.gamecontent.io/images/skin/";
    private const string CdnCaseBase = "https://cdn6.gamecontent.io/images/case/";

    public static IEnumerable<string> GetCandidateImageUrls(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
            yield break;

        yield return url;

        string? path = null;
        try
        {
            path = new Uri(url).AbsolutePath;
        }
        catch
        {
        }

        if (string.IsNullOrEmpty(path))
            yield break;

        string fileName = Path.GetFileName(path);
        string dirPath = path.Substring(0, path.Length - fileName.Length).TrimEnd('/');
        if (string.IsNullOrEmpty(fileName))
            yield break;

        string rawName = fileName;
        string[] prefixes = { "middle-", "small-", "large-", "thumb-" };
        foreach (string prefix in prefixes)
        {
            if (rawName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                rawName = rawName.Substring(prefix.Length);
                break;
            }
        }

        string[] targets = { "middle-", "thumb-", "large-" };
        foreach (string target in targets)
        {
            foreach (string candidate in GetFormatVariants(target + rawName))
            {
                string fullCandidate = CdnBaseUrl.TrimEnd('/') + dirPath + "/" + candidate;
                if (!string.Equals(fullCandidate, url, StringComparison.OrdinalIgnoreCase))
                {
                    yield return fullCandidate;
                }
            }
        }
    }

    private static IEnumerable<string> GetFormatVariants(string name)
    {
        // Prefer PNG first since GDI+ Image.FromStream cannot natively decode WebP.
        if (name.EndsWith(".webp", StringComparison.OrdinalIgnoreCase))
        {
            yield return name.Substring(0, name.Length - 5) + ".png";
            yield return name;
        }
        else if (name.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
        {
            yield return name;
            yield return name.Substring(0, name.Length - 4) + ".webp";
        }
        else if (!name.Contains('.'))
        {
            yield return name + ".png";
            yield return name;
            yield return name + ".webp";
        }
        else
        {
            yield return name;
        }
    }

    public static DropItem? Parse(JsonElement json)
    {
        try
        {
            string id = "";
            if (json.TryGetProperty("id", out var idProp))
            {
                id = idProp.ValueKind == JsonValueKind.Number ? idProp.GetRawText() : (idProp.GetString() ?? "");
            }

            double price = json.TryGetProperty("price", out var priceProp) ? ParseDouble(priceProp) : 0.0;

            string skinName = "";
            string rarity = "";
            string skinImage = "";
            int skinId = 0;

            if (json.TryGetProperty("asset", out var assetProp) && assetProp.ValueKind == JsonValueKind.Object)
            {
                skinName = assetProp.TryGetProperty("name", out var n) ? (n.GetString() ?? "") : "";
                if (assetProp.TryGetProperty("rarity", out var r))
                {
                    rarity = r.ValueKind == JsonValueKind.Number ? r.GetInt32().ToString() : (r.GetString() ?? "");
                }

                string[] imgProps = { "image", "img", "icon", "preview", "picture", "thumb", "thumbnail" };
                foreach (var prop in imgProps)
                {
                    if (assetProp.TryGetProperty(prop, out var imgElem) && imgElem.ValueKind == JsonValueKind.String)
                    {
                        skinImage = imgElem.GetString() ?? "";
                        if (!string.IsNullOrWhiteSpace(skinImage)) break;
                    }
                }

                if (assetProp.TryGetProperty("id", out var skinIdProp) && skinIdProp.ValueKind == JsonValueKind.Number)
                {
                    skinId = skinIdProp.GetInt32();
                }
            }

            string caseTitle = "";
            double casePrice = 0.0;
            int caseId = 0;
            string caseImage = "";

            if (json.TryGetProperty("case", out var caseProp) && caseProp.ValueKind == JsonValueKind.Object)
            {
                caseTitle = caseProp.TryGetProperty("title", out var ct) ? (ct.GetString() ?? "") : "";
                if (string.IsNullOrEmpty(caseTitle) && caseProp.TryGetProperty("slug", out var slugProp))
                {
                    caseTitle = slugProp.GetString() ?? "";
                }

                if (caseProp.TryGetProperty("threshold", out var thProp))
                {
                    casePrice = ParseDouble(thProp);
                }
                else if (caseProp.TryGetProperty("price", out var cp))
                {
                    casePrice = ParseDouble(cp);
                }

                if (caseProp.TryGetProperty("id", out var cid) && cid.ValueKind == JsonValueKind.Number)
                {
                    caseId = cid.GetInt32();
                }

                if (caseProp.TryGetProperty("images", out var cimgs) && cimgs.ValueKind == JsonValueKind.Object)
                {
                    if (cimgs.TryGetProperty("front", out var fimg)) caseImage = fimg.GetString() ?? "";
                    else if (cimgs.TryGetProperty("back", out var bimg)) caseImage = bimg.GetString() ?? "";
                }
                else if (caseProp.TryGetProperty("image", out var cimg))
                {
                    caseImage = cimg.GetString() ?? "";
                }
            }

            string userName = "";
            if (json.TryGetProperty("user", out var userProp) && userProp.ValueKind == JsonValueKind.Object)
            {
                userName = userProp.TryGetProperty("name", out var un) ? (un.GetString() ?? "") : "";
            }

            double multiplier = casePrice > 0.0 ? (price / casePrice) : 0.0;
            if (json.TryGetProperty("multiplier", out var multProp))
            {
                double m = ParseDouble(multProp);
                if (m > 0.0) multiplier = m;
            }

            string finalImageUrl = !string.IsNullOrEmpty(skinImage)
                ? BuildSkinUrl(skinId, skinImage)
                : BuildCaseUrl(caseId, caseImage);

            return new DropItem
            {
                Id = id,
                Name = skinName,
                Price = price,
                Image = finalImageUrl,
                Rarity = rarity,
                CaseTitle = caseTitle,
                CasePrice = casePrice,
                CaseId = caseId,
                User = userName,
                Multiplier = multiplier,
                Timestamp = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds() / 1000.0
            };
        }
        catch
        {
            return null;
        }
    }

    private static string BuildSkinUrl(int id, string img)
    {
        if (!TryNormalizeRelativeImage(img, out string normalized))
        {
            return normalized;
        }

        return $"{CdnSkinBase}{id}/middle-{normalized}";
    }

    private static string BuildCaseUrl(int id, string img)
    {
        if (!TryNormalizeRelativeImage(img, out string normalized))
        {
            return normalized;
        }

        return id > 0 ? $"{CdnCaseBase}{id}/middle-{normalized}" : $"{CdnBaseUrl}images/case/middle-{normalized}";
    }

    private static bool TryNormalizeRelativeImage(string img, out string result)
    {
        if (string.IsNullOrWhiteSpace(img))
        {
            result = "";
            return false;
        }

        string trimmed = img.Trim();
        if (trimmed.StartsWith("//", StringComparison.Ordinal))
        {
            result = "https:" + trimmed;
            return false;
        }
        if (trimmed.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
            trimmed.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            result = trimmed;
            return false;
        }

        string[] prefixes = { "thumb-", "middle-", "large-", "small-" };
        foreach (var p in prefixes)
        {
            if (trimmed.StartsWith(p, StringComparison.OrdinalIgnoreCase))
            {
                trimmed = trimmed.Substring(p.Length);
                break;
            }
        }

        if (!trimmed.Contains('.'))
        {
            trimmed += ".png";
        }

        result = trimmed;
        return true;
    }

    private static double ParseDouble(JsonElement elem)
    {
        if (elem.ValueKind == JsonValueKind.Number)
        {
            return elem.GetDouble();
        }
        if (elem.ValueKind == JsonValueKind.String && double.TryParse(elem.GetString(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out var v))
        {
            return v;
        }
        return 0.0;
    }
}
