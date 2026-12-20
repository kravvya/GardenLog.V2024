using FluentValidation;
using PlantCatalog.Contract.Base;
using PlantCatalog.Contract.Commands;

namespace PlantCatalog.Contract.Validators;

public class SeedVendorValidator<T> : AbstractValidator<T> where T : SeedVendorBase
{
    public SeedVendorValidator()
    {
        RuleFor(v => v.Name).NotEmpty().Must(name => name?.Trim().Length is not > 120)
            .WithMessage("Name must be at most 120 characters.");
        RuleFor(v => v.WebSiteUrl).Must(value =>
        {
            var url = value?.Trim();
            return string.IsNullOrEmpty(url) || (url.Length <= 2048 &&
                Uri.TryCreate(url, UriKind.Absolute, out var uri) &&
                uri.Scheme is "http" or "https" && uri.Host.Length > 0);
        }).WithMessage("Enter an absolute HTTP or HTTPS website address of at most 2048 characters.");
        RuleFor(v => v.Notes).MaximumLength(2000);
    }
}

public sealed class CreateSeedVendorValidator : SeedVendorValidator<CreateSeedVendorCommand>;
public sealed class UpdateSeedVendorValidator : SeedVendorValidator<UpdateSeedVendorCommand>;
