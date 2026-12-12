using Legatus.Server.Auth;
using Legatus.Server.Data;

namespace Legatus.Server;

public sealed record ReviewBillingRequest(bool? Approved, string? Note);

public static class BillingEndpoints
{
    private const int MaxEvidenceBytes = 5 * 1024 * 1024;
    private const int MaxRequestBytes = MaxEvidenceBytes + 64 * 1024;

    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/billing")
            .RequireAuthorization()
            .RequireRateLimiting("billing");

        group.MapGet("", async (
            HttpContext http, IConfiguration configuration, PlanUsageService plans, BillingRepository billing) =>
        {
            string accountNumber = configuration["Billing:BankAccountNumber"] ?? "";
            if (accountNumber.Length == 0)
            {
                return ApiError.Create(
                    StatusCodes.Status503ServiceUnavailable, "billing_not_configured",
                    "Manual payment details are not configured. Contact the administrator.");
            }

            PlanUsage usage = await plans.GetUsageAsync(http.User.GetUserId(), http.RequestAborted);
            IReadOnlyList<BillingRequestRow> requests = await billing.GetUserRequestsAsync(
                http.User.GetUserId(), http.RequestAborted);

            return Results.Json(new
            {
                paymentMethod = "Online bank transfer",
                bankAccountNumber = accountNumber,
                usage,
                requests
            });
        });

        group.MapPost("/requests", async (HttpContext http, BillingRepository billing) =>
        {
            if (http.Request.ContentLength is > MaxRequestBytes)
            {
                return ApiError.Create(StatusCodes.Status413PayloadTooLarge, "evidence_too_large", "The screenshot must be 5 MB or smaller.");
            }
            if (!http.Request.HasFormContentType)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_form", "Submit the payment details as a multipart form.");
            }

            IFormCollection form = await http.Request.ReadFormAsync(http.RequestAborted);
            string planName = (form["plan"].ToString()).Trim();
            if (!PlanUsageService.AllPlans.Any(plan =>
                    (plan.Name == "Pro" || plan.Name == "Ultra")
                    && plan.Name.Equals(planName, StringComparison.OrdinalIgnoreCase)))
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_plan", "Choose Pro or Ultra.");
            }

            string transactionReference = form["transactionReference"].ToString().Trim();
            if (transactionReference.Length > 100)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_reference", "The transaction reference must be 100 characters or fewer.");
            }

            IFormFile? file = form.Files.GetFile("evidence");
            if (file is null || file.Length == 0)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "evidence_required", "Choose a payment screenshot.");
            }
            if (file.Length > MaxEvidenceBytes)
            {
                return ApiError.Create(StatusCodes.Status413PayloadTooLarge, "evidence_too_large", "The screenshot must be 5 MB or smaller.");
            }

            byte[] evidence;
            await using (Stream stream = file.OpenReadStream())
            {
                using var buffer = new MemoryStream((int)file.Length);
                await stream.CopyToAsync(buffer, http.RequestAborted);
                evidence = buffer.ToArray();
            }

            string? contentType = DetectImageType(evidence);
            if (contentType is null)
            {
                return ApiError.Create(StatusCodes.Status400BadRequest, "invalid_evidence", "Upload a valid PNG, JPEG or WebP image.");
            }

            long? requestId = await billing.CreateRequestAsync(
                http.User.GetUserId(),
                PlanUsageService.GetDefinition(planName).Name,
                transactionReference.Length == 0 ? null : transactionReference,
                evidence,
                contentType,
                http.RequestAborted);
            if (requestId is null)
            {
                return ApiError.Create(StatusCodes.Status409Conflict, "pending_request_exists", "You already have a payment request waiting for review.");
            }

            return Results.Created("/api/billing", new { requestId, status = "Pending" });
        });
    }

    private static string? DetectImageType(ReadOnlySpan<byte> bytes)
    {
        if (bytes.Length >= 8
            && bytes[..8].SequenceEqual(new byte[] { 137, 80, 78, 71, 13, 10, 26, 10 }))
        {
            return "image/png";
        }

        if (bytes.Length >= 3 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff)
        {
            return "image/jpeg";
        }

        if (bytes.Length >= 12
            && bytes[..4].SequenceEqual("RIFF"u8)
            && bytes[8..12].SequenceEqual("WEBP"u8))
        {
            return "image/webp";
        }

        return null;
    }
}
