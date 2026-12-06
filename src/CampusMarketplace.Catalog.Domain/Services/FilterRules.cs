using System.Diagnostics.CodeAnalysis;

namespace CampusMarketplace.Catalog.Domain.Services
{
    public static class FilterRules
    {
        // Collects price errors instead of throwing, because filter validation reports every problem at once.
        public static (decimal? MinPrice, decimal? MaxPrice) ValidatePrices(decimal? minPrice, decimal? maxPrice, List<string> errors)
        {
            decimal? acceptedMin = minPrice;
            decimal? acceptedMax = maxPrice;

            if (minPrice is < 0)
            {
                errors.Add("MinPrice cannot be negative.");
                acceptedMin = null;
            }

            if (maxPrice is < 0)
            {
                errors.Add("MaxPrice cannot be negative.");
                acceptedMax = null;
            }

            if (acceptedMin is not null && acceptedMax is not null && acceptedMin > acceptedMax)
            {
                errors.Add("MinPrice cannot be greater than MaxPrice.");
            }

            return (acceptedMin, acceptedMax);
        }

        public static bool IsSet([NotNullWhen(true)] string? value)
        {
            return !string.IsNullOrWhiteSpace(value);
        }

        public static string? Normalize(IEnumerable<string> allowedValues, string value)
        {
            var trimmed = value.Trim();
            return allowedValues.FirstOrDefault(allowed => string.Equals(allowed, trimmed, StringComparison.OrdinalIgnoreCase));
        }
    }
}
