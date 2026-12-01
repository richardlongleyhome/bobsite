using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace BobSite.Pages;

[ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
[IgnoreAntiforgeryToken]
public class ErrorModel : PageModel
{
    public string? RequestId { get; set; }

    public int StatusCodeValue { get; set; }

    public bool IsNotFound => StatusCodeValue == StatusCodes.Status404NotFound;

    public void OnGet(int? code) => Populate(code);

    public void OnPost(int? code) => Populate(code);

    private void Populate(int? code)
    {
        RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        StatusCodeValue = code ?? StatusCodes.Status500InternalServerError;
    }
}
