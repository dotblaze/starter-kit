using Microsoft.AspNetCore.Mvc;
using StarterKit.Enums;
using StarterKit.Models;
using StarterKit.Requests;

namespace StarterKit.Controllers;

public class UsersController : BaseController
{
    public async Task<IActionResult> Index() => View("users/Index", await Models.User.OrderBy(u => u.Id).Paginate(15));

    public IActionResult Create() => View("users/Form", new User());

    public async Task<IActionResult> Edit(long id) => View("users/Form", await Models.User.FindOrFail(id));

    public async Task<IActionResult> Store(SaveUserRequest request)
    {
        var user = new User
        {
            Name = request.Name,
            Email = request.Email,
            Role = RoleExtensions.FromValue(request.Role),
            Password = request.Password,
        };
        await user.Save();
        return RedirectRoute("users.index").With("status", "User created. They can request a verification email after logging in.");
    }

    public async Task<IActionResult> Update(long id, SaveUserRequest request)
    {
        var user = await Models.User.FindOrFail(id);
        var role = RoleExtensions.FromValue(request.Role);
        if (user.Id == Auth.User<User>()!.Id && role != Role.Admin) throw new AuthorizationException();
        var oldEmail = user.Email;
        var emailChanged = oldEmail != request.Email;
        var credentialsChanged = emailChanged || !string.IsNullOrEmpty(request.Password) || user.Role != role;
        user.Name = request.Name;
        user.Email = request.Email;
        user.Role = role;
        if (emailChanged) user.EmailVerifiedAt = null;
        if (!string.IsNullOrEmpty(request.Password)) user.Password = request.Password;
        if (credentialsChanged) user.RememberToken = Str.Random(60);
        await DB.Transaction(async () =>
        {
            await user.Save();
            if (credentialsChanged)
            {
                await user.Tokens().Delete();
                await DB.Table("password_reset_tokens").WhereIn("email", new[] { oldEmail, user.Email }).Delete();
            }
        });
        return RedirectRoute("users.index").With("status", "User updated.");
    }

    public async Task<IActionResult> Notify(long id)
    {
        var user = await Models.User.FindOrFail(id);
        await new Jobs.SendSampleNotification { UserId = user.Id }.Dispatch();
        const string message = "Notification job dispatched. The recipient must be online when it runs.";
        if (Request.WantsJson()) return Json(new { message });
        return Back("/users").With("status", message);
    }

    public async Task<IActionResult> Destroy(long id, [FromForm] string? deletePassword)
    {
        var user = await Models.User.FindOrFail(id);
        if (user.Id == Auth.User<User>()!.Id) throw new AuthorizationException("You cannot delete your own account here.");
        if (string.IsNullOrEmpty(deletePassword) || !Auth.ValidatePassword(deletePassword))
            return RedirectRoute("users.edit", new { id }).WithErrors(new { DeletePassword = "The provided password is incorrect." });
        await user.DeleteAccount();
        return RedirectRoute("users.index").With("status", "User deleted.");
    }
}
