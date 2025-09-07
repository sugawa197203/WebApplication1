using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using WebApplication1.Models;
using Microsoft.AspNetCore.Hosting;
using System.Text.Json;

namespace WebApplication1.Controllers
{
    public class HomeController : Controller
    {
        private readonly ILogger<HomeController> _logger;
        private readonly IWebHostEnvironment _env;
        private const int MaxHobbyImages = 5;
        private const string FormJsonRelativePath = "json/form.json"; // under wwwroot

        public HomeController(ILogger<HomeController> logger, IWebHostEnvironment env)
        {
            _logger = logger;
            _env = env;
        }

        private string EnsureDirAndGetPath()
        {
            var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var dir = Path.Combine(webRoot, "json");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return Path.Combine(webRoot, FormJsonRelativePath.Replace('/', Path.DirectorySeparatorChar));
        }

        private (PersonFormModel? model, bool ok) TryLoadSavedModel()
        {
            try
            {
                var path = EnsureDirAndGetPath();
                if (!System.IO.File.Exists(path)) return (null, false);
                var json = System.IO.File.ReadAllText(path);
                var stored = JsonSerializer.Deserialize<PersonFormModel>(json);
                return (stored, stored != null);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Failed to load saved form json");
                return (null, false);
            }
        }

        [HttpGet]
        public IActionResult Index()
        {
            var (model, ok) = TryLoadSavedModel();
            if (!ok || model == null)
            {
                model = new PersonFormModel();
            }
            else
            {
                // Convert stored URLs to preview (already relative URLs to files).
                // Populate ImageIds from filenames hobby image X.jpeg
                model.Hobby.ImageIds = new List<int>();
                if (model.Hobby.ImageDataUrls != null)
                {
                    foreach (var url in model.Hobby.ImageDataUrls)
                    {
                        // Expect /image/{n}.jpeg
                        var file = Path.GetFileName(url);
                        if (int.TryParse(Path.GetFileNameWithoutExtension(file), out var id))
                        {
                            model.Hobby.ImageIds.Add(id);
                        }
                    }
                }
            }
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Index(PersonFormModel model)
        {
            if (!ModelState.IsValid)
            {
                _logger.LogWarning("Form submission has validation errors.");
                return View(model);
            }

            var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var imageDir = Path.Combine(webRoot, "image");
            if (!Directory.Exists(imageDir)) Directory.CreateDirectory(imageDir);

            // load previous json (if any) to know existing files
            var (prevModel, _) = TryLoadSavedModel();
            var existingIds = new HashSet<int>();
            if (prevModel?.Hobby.ImageDataUrls != null)
            {
                foreach (var url in prevModel.Hobby.ImageDataUrls)
                {
                    var file = Path.GetFileName(url);
                    if (int.TryParse(Path.GetFileNameWithoutExtension(file), out var id)) existingIds.Add(id);
                }
            }

            // Determine changed hobby images
            // Client should send ImageIds for existing images; new images get id 0.
            var incomingIds = model.Hobby.ImageIds ?? new List<int>();
            var newImages = new List<(IFormFile file, int slot)>();

            // We'll assign IDs 1..5 sequentially, reusing existing where possible.
            // If an incoming id is 0, mark slot for new assignment.
            // Strategy: collect existing ids still referenced; remove others (changed). For each 0 assign first free id.
            var stillReferenced = new HashSet<int>(incomingIds.Where(i => i > 0));
            var freeIds = Enumerable.Range(1, MaxHobbyImages).Where(i => !stillReferenced.Contains(i)).ToList();

            // Pair model.Hobby.Images (new uploads) with 0 ids in order
            int newIdx = 0;
            foreach (var fid in incomingIds)
            {
                if (fid == 0 && newIdx < model.Hobby.Images.Count)
                {
                    if (freeIds.Count == 0) break; // safety
                    var assignId = freeIds[0];
                    freeIds.RemoveAt(0);
                    newImages.Add((model.Hobby.Images[newIdx], assignId));
                    newIdx++;
                }
            }

            // Save new uploads with naming {id}.jpeg (force .jpeg) converting if necessary
            foreach (var (file, id) in newImages)
            {
                if (file is { Length: > 0 })
                {
                    var destPath = Path.Combine(imageDir, id + ".jpeg");
                    await using var fs = new FileStream(destPath, FileMode.Create);
                    await file.CopyToAsync(fs);
                }
            }

            // Save icon (always as icon.jpeg) if provided
            if (model.Icon is { Length: > 0 })
            {
                var iconPath = Path.Combine(imageDir, "icon.jpeg");
                await using var fs = new FileStream(iconPath, FileMode.Create);
                await model.Icon.CopyToAsync(fs);
                model.IconDataUrl = "/image/icon.jpeg";
            }
            else
            {
                // Preserve previous icon url if exists
                if (prevModel?.IconDataUrl != null)
                    model.IconDataUrl = prevModel.IconDataUrl;
            }

            // Build final hobby image urls based on existing + newly saved
            var finalUrls = new List<string>();
            // Include referenced existing ids that were not replaced
            foreach (var id in stillReferenced.OrderBy(i => i))
            {
                // Confirm file exists
                var p = Path.Combine(imageDir, id + ".jpeg");
                if (System.IO.File.Exists(p)) finalUrls.Add("/image/" + id + ".jpeg");
            }
            // Include new images (already saved) in ID order
            foreach (var (_, id) in newImages.OrderBy(t => t.slot))
            {
                var p = Path.Combine(imageDir, id + ".jpeg");
                if (System.IO.File.Exists(p)) finalUrls.Add("/image/" + id + ".jpeg");
            }

            model.Hobby.ImageDataUrls = finalUrls;

            // Persist JSON (without raw IFormFile objects)
            var persistModel = new PersonFormModel
            {
                Name = model.Name,
                Age = model.Age,
                Gender = model.Gender,
                IconDataUrl = model.IconDataUrl,
                Hobby = new HobbyInput
                {
                    Name = model.Hobby.Name,
                    ImageDataUrls = finalUrls,
                    ImageIds = finalUrls.Select(u => int.Parse(Path.GetFileNameWithoutExtension(u))).ToList()
                }
            };

            var jsonPath = EnsureDirAndGetPath();
            var json = JsonSerializer.Serialize(persistModel, new JsonSerializerOptions { WriteIndented = true });
            System.IO.File.WriteAllText(jsonPath, json);

            TempData["ResultModel"] = json; // reuse
            return RedirectToAction(nameof(Result));
        }

        [HttpGet]
        public IActionResult Result()
        {
            if (TempData.TryGetValue("ResultModel", out var jsonObj) && jsonObj is string json)
            {
                try
                {
                    var model = JsonSerializer.Deserialize<PersonFormModel>(json);
                    if (model != null)
                    {
                        return View(model);
                    }
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Failed to deserialize ResultModel from TempData");
                }
            }
            return RedirectToAction(nameof(Index));
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
