
using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using UpaLog.Web.Models;
using UpaLog.Web.Services;

namespace UpaLog.Web.Controllers;

public class UtilitiesController : Controller
{
    private readonly IUtilityService _utilities;
    private readonly IUtilityFileStorageService _fileStorage;

    public UtilitiesController(
        IUtilityService utilities,
        IUtilityFileStorageService fileStorage)
    {
        _utilities = utilities;
        _fileStorage = fileStorage;
    }

    [HttpGet]
    public IActionResult Index()
    {
        return View(_utilities.Get());
    }

    [HttpGet]
    public async Task<IActionResult> BillFile(
        string? key,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(key))
        {
            return NotFound();
        }

        Stream? stream;
        try
        {
            stream = await _fileStorage.OpenReadAsync(key, cancellationToken);
        }
        catch (InvalidOperationException)
        {
            return NotFound();
        }

        if (stream is null)
        {
            return NotFound();
        }

        var contentType = Path.GetExtension(key).ToLowerInvariant() switch
        {
            ".pdf" => "application/pdf",
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            _ => null
        };

        if (contentType is null)
        {
            await stream.DisposeAsync();
            return NotFound();
        }

        return File(stream, contentType);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [RequestSizeLimit(6 * 1024 * 1024)]
    public IActionResult Confirm(BillInput input)
    {
        var readings = new Dictionary<int, decimal>();

        foreach (var field in Request.Form)
        {
            if (!field.Key.StartsWith(
                "Reading-",
                StringComparison.Ordinal))
            {
                continue;
            }

            string roomIdText = field.Key["Reading-".Length..];

            if (!int.TryParse(roomIdText, out int roomId))
            {
                ModelState.AddModelError(
                    "",
                    "An invalid room identifier was submitted.");

                continue;
            }

            if (!decimal.TryParse(
                field.Value.ToString(),
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out decimal currentReading))
            {
                ModelState.AddModelError(
                    "",
                    $"Enter a valid meter reading for room {roomId}.");

                continue;
            }

            if (!readings.TryAdd(roomId, currentReading))
            {
                ModelState.AddModelError(
                    "",
                    $"Duplicate meter reading submitted for room {roomId}.");
            }
        }

        if (input.DueDate == default)
        {
            ModelState.AddModelError(
                nameof(input.DueDate),
                "Please enter a valid bill due date.");
        }

        if (!ModelState.IsValid)
        {
            return View("Index", BuildViewModel(input, readings));
        }

        try
        {
            _utilities.ConfirmSplit(input, readings);

            TempData["Flash"] = "Utility bill split confirmed successfully.";

            return RedirectToAction(nameof(Index));
        }
        catch (InvalidOperationException ex)
        {
            ModelState.AddModelError("", ex.Message);

            return View("Index", BuildViewModel(input, readings));
        }
    }

    private UtilitiesViewModel BuildViewModel(
        BillInput input,
        IDictionary<int, decimal> readings)
    {
        var model = _utilities.Get();

        model.BillUtility = input.Utility;
        model.Provider = input.Provider;
        model.AccountNumber = input.AccountNumber;
        model.BillNumber = input.BillNumber;
        model.BillPeriod = input.BillPeriod;

        model.BillTotal = input.BillTotal.ToString(
            "0.00",
            CultureInfo.InvariantCulture);

        model.DueDate = input.DueDate == default
            ? ""
            : input.DueDate.ToString("yyyy-MM-dd");

        foreach (var row in model.Readings)
        {
            if (readings.TryGetValue(row.RoomId, out decimal current))
            {
                row.Current = current.ToString(
                    "0.##",
                    CultureInfo.InvariantCulture);
            }
        }

        return model;
    }
}
