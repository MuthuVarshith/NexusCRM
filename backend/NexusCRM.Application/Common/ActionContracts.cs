using FluentValidation;

namespace NexusCRM.Application.Common;

public record AssignRequest(Guid? OwnerId, uint Version);

public class AssignRequestValidator : AbstractValidator<AssignRequest>;

public record PersonDto(Guid Id, string Name);

public record AddressDto(string? Street, string? City, string? State, string? PostalCode, string? Country)
{
    public Domain.Crm.Address ToAddress() => new()
    {
        Street = Text.Clean(Street),
        City = Text.Clean(City),
        State = Text.Clean(State),
        PostalCode = Text.Clean(PostalCode),
        Country = Text.Clean(Country)
    };
}

public class AddressValidator : AbstractValidator<AddressDto>
{
    public AddressValidator()
    {
        RuleFor(x => x.Street).OptionalText();
        RuleFor(x => x.City).OptionalText(100);
        RuleFor(x => x.State).OptionalText(100);
        RuleFor(x => x.PostalCode).OptionalText(20);
        RuleFor(x => x.Country).OptionalText(100);
    }
}
