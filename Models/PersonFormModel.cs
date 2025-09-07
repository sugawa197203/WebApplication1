using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;
using WebApplication1.Attributes;

namespace WebApplication1.Models;

public enum GenderOption
{
    none,
    man,
    woman
}

public class HobbyInput
{
    [Display(Name = "趣味名")]
    public string? Name { get; set; }

    [Display(Name = "趣味画像 (最大5枚)")]
    [FileContentType("image/png", "image/jpeg")]
    [FileSize(100 * 1024 * 1024)] // 100MB
    public List<IFormFile> Images { get; set; } = new();

    // 既存/新規判定用 ID リスト (1~5), 新規は 0
    public List<int> ImageIds { get; set; } = new();

    public List<string> ImageDataUrls { get; set; } = new();
}

public class PersonFormModel
{
    [Required]
    [Display(Name = "名前")]
    public string Name { get; set; } = string.Empty;

    [Range(0, 150)]
    [Display(Name = "年齢")]
    public int Age { get; set; }

    [Display(Name = "性別")]
    public GenderOption Gender { get; set; } = GenderOption.none;

    [Display(Name = "アイコン画像")]
    [FileContentType("image/png", "image/jpeg")]
    public IFormFile? Icon { get; set; }

    public string? IconDataUrl { get; set; }

    [Display(Name = "趣味")]
    public HobbyInput Hobby { get; set; } = new();
}
