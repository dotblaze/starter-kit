using BladeStarterKit.Models;
using FluentValidation;

namespace BladeStarterKit.Requests;

public class UpdateProfileRequest : FormRequest<UpdateProfileRequest>
{
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";

    public override void Rules(RuleSet<UpdateProfileRequest> r)
    {
        var id = Auth.User<User>()!.Id;
        r.Field(x => x.Name).NotEmpty().MaximumLength(255);
        r.Field(x => x.Email).NotEmpty().EmailAddress().MaximumLength(255)
            .MustAsync(async (email, _) => !await User.Where(u => u.Email == email && u.Id != id).Exists())
            .WithMessage("This email is already registered.");
    }
}
