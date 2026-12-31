using Gradebook.Core.Data;
using Gradebook.Core.Models;
using Gradebook.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace Gradebook.Core.Services;

public class AuthService(IDbContextFactory<GradebookContext> factory, AppSession session, TimeProvider time)
{
    public const int MaxAttempts = 5;
    public static readonly TimeSpan BlockTime = TimeSpan.FromMinutes(1);

    private const string WrongLogin = "The username or password is not correct.";
    private const string WrongRecovery = "The username or recovery code is not correct.";

    // Stops several tries running at once from slipping past the 5-try limit.
    private static readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Creates an account and returns the new username.</summary>
    public async Task<string> SignUpAsync(string? fullName, string? email, string? recoveryCode,
        string? password, string? confirm)
    {
        var v = new Validator();
        var name = v.Required("FullName", fullName, "Full name");
        var mail = v.Email("Email", email);
        CheckRecoveryCode(v, recoveryCode, password);
        CheckNewPassword(v, password, confirm);
        v.ThrowIfAny();

        await using var db = await factory.CreateDbContextAsync();
        if (await db.Teachers.AnyAsync(t => t.Email == mail))
            throw new UserException("Email", "An account with this email already exists.");

        var teacher = new Teacher
        {
            FullName = name,
            Email = mail,
            Username = await UniqueUsernameAsync(db, mail),
            PasswordHash = await PasswordHasher.HashAsync(password!),
            RecoveryCodeHash = await PasswordHasher.HashAsync(recoveryCode!),
            CreatedUtc = time.GetUtcNow().UtcDateTime
        };
        db.Teachers.Add(teacher);
        await db.SaveFriendlyAsync();
        return teacher.Username;
    }

    public async Task LoginAsync(string? usernameOrEmail, string? password, bool rememberUsername)
    {
        var id = usernameOrEmail?.Trim() ?? "";
        if (id.Length == 0 || string.IsNullOrEmpty(password))
            throw new UserException("Enter your username and password.");

        await using var db = await factory.CreateDbContextAsync();
        var teacher = await CheckSecretAsync(db, () => FindAsync(db, id), password, t => t.PasswordHash, WrongLogin);

        session.RememberedUsername = rememberUsername ? id : null;
        session.SignIn(teacher);
    }

    public async Task UnlockAsync(string? password)
    {
        var id = session.SignedInTeacherId ?? throw new UserException("Please log in again.");
        if (string.IsNullOrEmpty(password)) throw new UserException("Enter your password or PIN.");

        await using var db = await factory.CreateDbContextAsync();
        var teacher = await CheckSecretAsync(db, () => db.Teachers.SingleOrDefaultAsync(t => t.Id == id),
            password, t => t.PasswordHash, "That password or PIN is not correct.");
        session.SignIn(teacher);
    }

    public async Task ChangePasswordAsync(string? current, string? password, string? confirm)
    {
        var id = session.RequireTeacher();
        var v = new Validator();
        if (string.IsNullOrEmpty(current)) v.Add("Current", "Enter your current password or PIN.");
        CheckNewPassword(v, password, confirm);
        if (password == current) v.Add("Password", "The new password must be different from the current one.");
        v.ThrowIfAny();

        await using var db = await factory.CreateDbContextAsync();
        var teacher = await CheckSecretAsync(db, () => db.Teachers.SingleOrDefaultAsync(t => t.Id == id),
            current!, t => t.PasswordHash, "The current password or PIN is not correct.");

        await SetPasswordAsync(teacher, password!);
        await db.SaveFriendlyAsync();
    }

    public async Task RecoverAsync(string? usernameOrEmail, string? recoveryCode, string? password, string? confirm)
    {
        var id = usernameOrEmail?.Trim() ?? "";
        var v = new Validator();
        if (id.Length == 0) v.Add("Username", "Enter your username or email.");
        if (string.IsNullOrEmpty(recoveryCode)) v.Add("RecoveryCode", "Enter your recovery code.");
        CheckNewPassword(v, password, confirm);
        v.ThrowIfAny();

        await using var db = await factory.CreateDbContextAsync();
        var teacher = await CheckSecretAsync(db, () => FindAsync(db, id), recoveryCode!,
            t => t.RecoveryCodeHash, WrongRecovery);

        await SetPasswordAsync(teacher, password!);
        await db.SaveFriendlyAsync();
    }

    /// <summary>The one place that counts wrong tries and blocks an account.</summary>
    private async Task<Teacher> CheckSecretAsync(GradebookContext db, Func<Task<Teacher?>> find, string secret,
        Func<Teacher, string> hash, string wrongMessage)
    {
        await _gate.WaitAsync();
        try
        {
            var teacher = await find();
            if (teacher is null)
            {
                // Do the same slow work, so timing does not reveal which usernames exist.
                await PasswordHasher.HashAsync(secret);
                throw new UserException(wrongMessage);
            }

            var now = time.GetUtcNow().UtcDateTime;
            if (teacher.LockedUntilUtc > now)
                throw new AccountBlockedException((int)Math.Ceiling((teacher.LockedUntilUtc.Value - now).TotalSeconds));

            if (!await PasswordHasher.VerifyAsync(secret, hash(teacher)))
            {
                teacher.FailedAttempts++;
                var block = teacher.FailedAttempts >= MaxAttempts;
                if (block)
                {
                    teacher.FailedAttempts = 0;
                    teacher.LockedUntilUtc = now + BlockTime;
                }

                await db.SaveChangesAsync();
                throw block
                    ? new AccountBlockedException((int)BlockTime.TotalSeconds)
                    : new UserException(wrongMessage);
            }

            teacher.FailedAttempts = 0;
            teacher.LockedUntilUtc = null;
            await db.SaveChangesAsync();
            return teacher;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static Task<Teacher?> FindAsync(GradebookContext db, string usernameOrEmail) =>
        db.Teachers.FirstOrDefaultAsync(t => t.Username == usernameOrEmail || t.Email == usernameOrEmail);

    private static async Task SetPasswordAsync(Teacher teacher, string password)
    {
        if (await PasswordHasher.VerifyAsync(password, teacher.RecoveryCodeHash))
            throw new UserException("Password", "The password must be different from your recovery code.");
        teacher.PasswordHash = await PasswordHasher.HashAsync(password);
    }

    private static void CheckNewPassword(Validator v, string? password, string? confirm)
    {
        if (CredentialRules.CheckPassword(password) is { } problem) v.Add("Password", problem);
        if (password != confirm) v.Add("Confirm", "The two entries do not match.");
    }

    private static void CheckRecoveryCode(Validator v, string? code, string? password)
    {
        if ((code?.Length ?? 0) < 8) v.Add("RecoveryCode", "The recovery code needs at least 8 characters.");
        else if (code!.Length > CredentialRules.MaxLength) v.Add("RecoveryCode", "The recovery code is too long.");
        else if (code == password) v.Add("RecoveryCode", "The recovery code must be different from the password.");
    }

    private static async Task<string> UniqueUsernameAsync(GradebookContext db, string email)
    {
        var start = new string(email.Split('@')[0].ToLowerInvariant()
            .Where(c => char.IsLetterOrDigit(c) || c is '.' or '_' or '-').ToArray());
        if (start.Length == 0) start = "teacher";

        var username = start;
        for (var n = 2; await db.Teachers.AnyAsync(t => t.Username == username); n++)
            username = $"{start}{n}";
        return username;
    }
}
