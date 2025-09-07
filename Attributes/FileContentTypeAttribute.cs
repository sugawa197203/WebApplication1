using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace WebApplication1.Attributes;

/// <summary>
/// Validates that an uploaded file (IFormFile) OR a collection of files (IEnumerable&lt;IFormFile&gt;) has only allowed content types.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class FileContentTypeAttribute : ValidationAttribute
{
    private readonly HashSet<string> _allowed;

    public FileContentTypeAttribute(params string[] allowedContentTypes)
    {
        _allowed = allowedContentTypes is { Length: > 0 }
            ? new HashSet<string>(allowedContentTypes, StringComparer.OrdinalIgnoreCase)
            : new HashSet<string>(StringComparer.OrdinalIgnoreCase);
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null) return ValidationResult.Success; // optional

        // Single file
        if (value is IFormFile single)
        {
            return ValidateFile(single, validationContext.DisplayName);
        }

        // Multiple files (List<IFormFile>, IFormFile[] etc.)
        if (value is IEnumerable<IFormFile> files)
        {
            int index = 0;
            foreach (var f in files)
            {
                // Skip null placeholders
                if (f == null) { index++; continue; }
                var result = ValidateFile(f, $"{validationContext.DisplayName}[{index}]");
                if (result != ValidationResult.Success)
                {
                    return result;
                }
                index++;
            }
            return ValidationResult.Success;
        }

        // Unsupported type
        return new ValidationResult("ファイル形式が正しくありません。");
    }

    private ValidationResult? ValidateFile(IFormFile file, string displayName)
    {
        if (_allowed.Count == 0 || _allowed.Contains(file.ContentType))
        {
            return ValidationResult.Success;
        }
        var allowedList = string.Join(", ", _allowed);
        return new ValidationResult($"{displayName}: 許可されていないコンテンツタイプ ({file.ContentType})。許可: {allowedList}");
    }
}
