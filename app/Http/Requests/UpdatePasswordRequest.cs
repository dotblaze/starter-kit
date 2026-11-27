using FluentValidation;

namespace BladeStarterKit.Requests;

public class UpdatePasswordRequest : FormRequest<UpdatePasswordRequest>
{
    public string CurrentPassword { get; set; } = "";
    public string Password { get; set; } = "";
    public string PasswordConfirmation { get; set; } = "";

    public override void Rules(RuleSet<UpdatePasswordRequest> r)
    {
        r.Field(x => x.CurrentPassword).NotEmpty().Must(Auth.ValidatePassword)
            .WithMessage("The current password is incorrect.");
        r.Field(x => x.Password).NotEmpty().MinimumLength(8);
        r.Field(x => x.PasswordConfirmation).Equal(x => x.Password).WithMessage("The passwords do not match.");
    }
}
