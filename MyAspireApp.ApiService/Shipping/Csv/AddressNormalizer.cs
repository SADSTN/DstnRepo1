using System.Text.RegularExpressions;
using MyAspireApp.ApiService.Shipping.Contracts;

namespace MyAspireApp.ApiService.Shipping.Csv;

public sealed partial class AddressNormalizer
{
    private static readonly string[] AllowedCountries = ["US", "CA"];
    private static readonly HashSet<string> UsStates =
    [
        "AL","AK","AZ","AR","CA","CO","CT","DE","FL","GA","HI","ID","IL","IN","IA","KS","KY","LA","ME","MD","MA","MI","MN","MS","MO","MT","NE","NV","NH","NJ","NM","NY","NC","ND","OH","OK","OR","PA","RI","SC","SD","TN","TX","UT","VT","VA","WA","WV","WI","WY","DC"
    ];

    private static readonly HashSet<string> CaRegions = ["AB","BC","MB","NB","NL","NS","NT","NU","ON","PE","QC","SK","YT"];

    public (NormalizedDestination? Destination, string? Issue) Normalize(string street, string city, string state, string postalCode, string country)
    {
        street = CollapseWhitespace(street.Trim());
        city = CollapseWhitespace(city.Trim());
        state = state.Trim().ToUpperInvariant();
        country = country.Trim().ToUpperInvariant();
        postalCode = postalCode.Trim().ToUpperInvariant();

        if (string.IsNullOrWhiteSpace(street) || string.IsNullOrWhiteSpace(city) || string.IsNullOrWhiteSpace(state) || string.IsNullOrWhiteSpace(postalCode))
        {
            return (null, "Destination fields are required.");
        }

        if (!AllowedCountries.Contains(country, StringComparer.Ordinal))
        {
            return (null, "Only US and CA destinations are supported.");
        }

        if (country == "US")
        {
            if (!UsStates.Contains(state))
            {
                return (null, "State must be a valid two-letter US code.");
            }

            postalCode = NormalizeUsPostalCode(postalCode);
            if (postalCode.Length is not 5 and not 10)
            {
                return (null, "Postal code must be a valid US ZIP or ZIP+4.");
            }
        }
        else
        {
            if (!CaRegions.Contains(state))
            {
                return (null, "Province or territory must be a valid two-letter CA code.");
            }

            postalCode = NormalizeCanadianPostalCode(postalCode);
            if (!CanadianPostalCodeRegex().IsMatch(postalCode))
            {
                return (null, "Postal code must be a valid Canadian postal code.");
            }
        }

        return (new NormalizedDestination(street, city, state, postalCode, country), null);
    }

    private static string NormalizeUsPostalCode(string postalCode)
    {
        var digits = postalCode.Replace("-", string.Empty, StringComparison.Ordinal);
        if (digits.Length == 9)
        {
            return string.Concat(digits.AsSpan(0, 5), "-", digits.AsSpan(5, 4));
        }

        return digits;
    }

    private static string NormalizeCanadianPostalCode(string postalCode)
    {
        var compact = postalCode.Replace(" ", string.Empty, StringComparison.Ordinal).ToUpperInvariant();
        return compact.Length == 6 ? $"{compact[..3]} {compact[3..]}" : compact;
    }

    private static string CollapseWhitespace(string input) => SpaceRegex().Replace(input, " ");

    [GeneratedRegex(@"\s+")]
    private static partial Regex SpaceRegex();

    [GeneratedRegex("^[A-Z][0-9][A-Z] [0-9][A-Z][0-9]$")]
    private static partial Regex CanadianPostalCodeRegex();
}