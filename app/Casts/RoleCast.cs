using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using StarterKit.Enums;

namespace StarterKit.Casts;

public sealed class RoleCast() : ValueConverter<Role, string>(
    role => role.GetValue(),
    value => RoleExtensions.FromValue(value));
