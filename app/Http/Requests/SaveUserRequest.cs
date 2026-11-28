using FluentValidation;
using Microsoft.AspNetCore.Mvc;
using StarterKit.Navigation;
using StarterKit.Models;

namespace StarterKit.Requests;

public class SaveUserRequest : FormRequest<SaveUserRequest>
{
    [FromRoute(Name = "id")] public long Id { get; set; }
    public string Name { get; set; } = "";
    public string Email { get; set; } = "";
    public string Role { get; set; } = "user";
    public string Password { get; set; } = "";
    public string PasswordConfirmation { get; set; } = "";

    public override bool Authorize() => Menus.CanAccess("users.index", Auth.User<User>());

    public override void Rules(RuleSet<SaveUserRequest> r)
    {
        r.Field(x => x.Name).NotEmpty().MaximumLength(255);
        r.Field(x => x.Email).NotEmpty().EmailAddress().MaximumLength(255)
            .MustAsync(async (email, _) => !await User.Where(u => u.Email == email && u.Id != Id).Exists())
            .WithMessage("This email is already registered.");
        r.Field(x => x.Role).Must(role => role is "admin" or "user").WithMessage("Choose a valid role.")
            .Must(role => Id != Auth.User<User>()!.Id || role == "admin")
            .WithMessage("You cannot change your own admin role here.");
        if (Id == 0) r.Field(x => x.Password).NotEmpty();
        if (Id == 0 || !string.IsNullOrEmpty(Password))
            r.Field(x => x.Password).MinimumLength(8);
        r.Field(x => x.PasswordConfirmation).Equal(x => x.Password).WithMessage("The passwords do not match.");
    }
}
