
using System.Globalization;
using UpaLog.Web.Models;
using Microsoft.AspNetCore.Http;

namespace UpaLog.Web.Services;

public sealed class UtilityCalculationService
{
    private const long MaxFileSize = 5 * 1024 * 1024;

    public string? ValidateBillFile(IFormFile? file)
    {
        if (file == null || file.Length == 0)
        {
            return "Attach a copy of the provider's bill to continue.";
        }

        if (file.Length > MaxFileSize)
        {
            return "Choose a JPG, PNG, or PDF file up to 5 MB.";
        }

        string extension = Path.GetExtension(file.FileName)
            .ToLowerInvariant();

        string contentType = (file.ContentType ?? "")
           .ToLowerInvariant();

        string expectedContentType = extension switch
        {
            ".jpg" or ".jpeg" => "image/jpeg",
            ".png" => "image/png",
            ".pdf" => "application/pdf",
            _ => ""
        };

        if (string.IsNullOrEmpty(expectedContentType))
        {
            return "Only JPG, PNG, and PDF files are allowed.";
        }

        if (contentType != expectedContentType)
        {
            return "The uploaded file type does not match its extension.";
        }

        using Stream stream = file.OpenReadStream();

        byte[] header = new byte[8];
        int bytesRead = stream.Read(header, 0, header.Length);

        bool validSignature = extension switch
        {
            ".jpg" or ".jpeg" =>
                bytesRead >= 3 &&
                header[0] == 0xFF &&
                header[1] == 0xD8 &&
                header[2] == 0xFF,

            ".png" =>
                bytesRead >= 8 &&
                header[0] == 0x89 &&
                header[1] == 0x50 &&
                header[2] == 0x4E &&
                header[3] == 0x47 &&
                header[4] == 0x0D &&
                header[5] == 0x0A &&
                header[6] == 0x1A &&
                header[7] == 0x0A,

            ".pdf" =>
                bytesRead >= 5 &&
                header[0] == 0x25 &&
                header[1] == 0x50 &&
                header[2] == 0x44 &&
                header[3] == 0x46 &&
                header[4] == 0x2D,

            _ => false
        };

        if (!validSignature)
        {
            return "The uploaded file is not a valid JPG, PNG, or PDF document.";
        }

        return null;
    }

    public List<ReadingRow> CalculateShares(
        List<ReadingRow> existingReadings,
        IDictionary<int, decimal> currentReadings,
        decimal billTotal)
    {
        if (billTotal <= 0)
        {
            throw new InvalidOperationException(
                "Bill total must be greater than zero.");
        }

        if (existingReadings == null || existingReadings.Count == 0)
        {
            throw new InvalidOperationException(
                "No occupied rooms are available for the utility split.");
        }

        if (currentReadings.Count != existingReadings.Count)
        {
            throw new InvalidOperationException(
                "Please enter a current meter reading for every occupied room.");
        }

        var consumption = new List<decimal>();

        foreach (var room in existingReadings)
        {
            if (!currentReadings.TryGetValue(room.RoomId, out decimal current))
            {
                throw new InvalidOperationException(
                    $"Missing current meter reading for {room.Room}.");
            }

            string previousText = room.Previous.Replace(",", "");

            if (!decimal.TryParse(
                previousText,
                NumberStyles.Number,
                CultureInfo.InvariantCulture,
                out decimal previous))
            {
                throw new InvalidOperationException(
                    $"Invalid previous reading for {room.Room}.");
            }

            if (current < 0)
            {
                throw new InvalidOperationException(
                    $"The reading for {room.Room} cannot be negative.");
            }

            if (current < previous)
            {
                throw new InvalidOperationException(
                    $"Reading for {room.Room} is lower than the previous reading ({previous:N2}).");
            }

            consumption.Add(current - previous);
        }

        decimal totalConsumption = consumption.Sum();

        if (totalConsumption <= 0)
        {
            throw new InvalidOperationException(
                "Total consumption must be greater than zero before the bill can be split.");
        }

        // Calculate each room's raw share.
        var rawShares = consumption
            .Select(used => (used / totalConsumption) * billTotal)
            .ToList();

        // Round each share to the nearest peso.
        var roundedShares = rawShares
            .Select(share => decimal.Round(
                share,
                0,
                MidpointRounding.AwayFromZero))
            .ToList();

        // Add the rounding difference to the largest share.
        decimal remainder = billTotal - roundedShares.Sum();

        int largestShareIndex = rawShares.IndexOf(rawShares.Max());

        roundedShares[largestShareIndex] += remainder;

        var results = new List<ReadingRow>();

        for (int i = 0; i < existingReadings.Count; i++)
        {
            var room = existingReadings[i];

            results.Add(new ReadingRow
            {
                RoomId = room.RoomId,
                Room = room.Room,
                Tenant = room.Tenant,
                Previous = room.Previous,
                Current = currentReadings[room.RoomId]
                    .ToString("0.##", CultureInfo.InvariantCulture),
                Used = consumption[i]
                    .ToString("0.##", CultureInfo.InvariantCulture),
                Share = "₱" + roundedShares[i].ToString(
                    "0.##",
                    CultureInfo.InvariantCulture)
            });
        }

        // Verify that no amount was lost during rounding.
        decimal finalTotal = roundedShares.Sum();

        if (finalTotal != billTotal)
        {
            throw new InvalidOperationException(
                "The calculated shares do not equal the provider bill total.");
        }

        return results;
    }
}
