using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace WebApplication1.Attributes;

/// <summary>
/// Validates that an uploaded file (IFormFile) or each file in a collection does not exceed the specified maximum size.
/// </summary>
[AttributeUsage(AttributeTargets.Property)]
public sealed class FileSizeAttribute : ValidationAttribute
{
    private readonly long _maxBytes;
    private readonly string _maxReadable;

    public FileSizeAttribute(long maxBytes)
    {
        _maxBytes = maxBytes;
        _maxReadable = ToReadableSize(_maxBytes);
        ErrorMessage = $"ファイルサイズは最大 {_maxReadable} までです。";
    }

    protected override ValidationResult? IsValid(object? value, ValidationContext validationContext)
    {
        if (value is null) return ValidationResult.Success;

        if (value is IFormFile single)
        {
            return ValidateFile(single, validationContext.DisplayName);
        }

        if (value is IEnumerable<IFormFile> files)
        {
            int index = 0;
            foreach (var f in files)
            {
                if (f == null) { index++; continue; }
                var result = ValidateFile(f, $"{validationContext.DisplayName}[{index}]");
                if (result != ValidationResult.Success) return result;
                index++;
            }
            return ValidationResult.Success;
        }

        return new ValidationResult("ファイルサイズ検証で不正な型です。");
    }

    private ValidationResult? ValidateFile(IFormFile file, string displayName)
    {
        if (file.Length <= _maxBytes) return ValidationResult.Success;
        return new ValidationResult($"{displayName}: {ToReadableSize(file.Length)} は上限 {_maxReadable} を超えています。");
    }

    private static string ToReadableSize(long bytes)
    {
        const double KB = 1024d;
        const double MB = KB * 1024d;
        const double GB = MB * 1024d;
        if (bytes >= GB) return (bytes / GB).ToString("0.##") + "GB";
        if (bytes >= MB) return (bytes / MB).ToString("0.##") + "MB";
        if (bytes >= KB) return (bytes / KB).ToString("0.##") + "KB";
        return bytes + "B";
    }
}
