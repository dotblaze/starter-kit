using BladeStarterKit.Models;
using BladeStarterKit.Requests;
using Microsoft.AspNetCore.Mvc;

namespace BladeStarterKit.Controllers;

public class SettingsController : BaseController
{
    public IActionResult Profile() => View("settings/Profile", Auth.User<User>()!);
    public IActionResult Password() => View("settings/Password");
    public IActionResult Appearance() => View("settings/Appearance");

    public async Task<IActionResult> UpdateProfile(UpdateProfileRequest request)
    {
        var user = Auth.User<User>()!;
        var oldEmail = user.Email;
        var emailChanged = user.Email != request.Email;
        user.Name = request.Name;
        user.Email = request.Email;
        if (emailChanged) user.EmailVerifiedAt = null;
        await DB.Transaction(async () =>
        {
            await user.Save();
            if (emailChanged)
                await DB.Table("password_reset_tokens").WhereIn("email", new[] { oldEmail, user.Email }).Delete();
        });
        if (emailChanged) await user.SendEmailVerificationNotification();
        return RedirectRoute("profile.edit").With("status", emailChanged
            ? "Profile updated. Please verify your new email address."
            : "Profile updated.");
    }

    public async Task<IActionResult> UpdatePassword(UpdatePasswordRequest request)
    {
        var user = Auth.User<User>()!;
        // Rotating the token invalidates remembered logins using the old password.
        user.RememberToken = Str.Random(60);
        await DB.Transaction(async () =>
        {
            await user.Update(new { request.Password });
            await DB.Table("password_reset_tokens").Where("email", user.Email).Delete();
        });
        await Auth.Login(user);
        return RedirectRoute("password.edit").With("status", "Password updated.");
    }

    public async Task<IActionResult> Destroy([FromForm] string? deletePassword)
    {
        if (string.IsNullOrEmpty(deletePassword) || !Auth.ValidatePassword(deletePassword))
            return RedirectRoute("profile.edit").WithErrors(new { DeletePassword = "The provided password is incorrect." });

        var user = Auth.User<User>()!;
        await Auth.Logout();
        await DB.Transaction(async () =>
        {
            await user.Tokens().Delete();
            await user.Notifications().Delete();
            await DB.Table("password_reset_tokens").Where("email", user.Email).Delete();
            await user.Delete();
        });
        return RedirectRoute("home").With("status", "Your account has been deleted.");
    }
}
