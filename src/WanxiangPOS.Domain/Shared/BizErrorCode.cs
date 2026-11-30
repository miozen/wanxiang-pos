namespace WanxiangPOS.Domain.Shared;

/// <summary>
/// 万象收银系统统一业务错误码。
/// </summary>
public enum BizErrorCode
{
    UnknownError = 1000,
    ValidationFailed = 1001,
    ConcurrencyConflict = 1002,
    DuplicateRequest = 1003,
    StateConflict = 1004,
    InsufficientStock = 2001,
    InsufficientBalance = 2002,
    AuthenticationFailed = 3001,
    UserDisabled = 3002,
    Forbidden = 3003,
    DuplicateUser = 3004,
    AdminProtected = 3005,
    PasswordPolicyViolation = 3006,
    PasswordChangeRequired = 3007,
    LegacyPasswordResetRequired = 3008,
    DatabaseInitFailed = 9001,
    MigrationFailed = 9002,
    BackupVerificationFailed = 9003,
    BackupRestoreFailed = 9004
}

public static class BizErrorCodeExtensions
{
    public static string ToCodeString(this BizErrorCode errorCode) => errorCode switch
    {
        BizErrorCode.ValidationFailed => "POS_VALIDATION_FAILED",
        BizErrorCode.ConcurrencyConflict => "POS_CONCURRENCY_CONFLICT",
        BizErrorCode.DuplicateRequest => "POS_DUPLICATE_REQUEST",
        BizErrorCode.StateConflict => "POS_STATE_CONFLICT",
        BizErrorCode.InsufficientStock => "POS_INSUFFICIENT_STOCK",
        BizErrorCode.InsufficientBalance => "POS_INSUFFICIENT_BALANCE",
        BizErrorCode.AuthenticationFailed => "AUTH_INVALID_CREDENTIALS",
        BizErrorCode.UserDisabled => "AUTH_USER_DISABLED",
        BizErrorCode.Forbidden => "AUTH_FORBIDDEN",
        BizErrorCode.DuplicateUser => "AUTH_DUPLICATE_USER",
        BizErrorCode.AdminProtected => "AUTH_ADMIN_PROTECTED",
        BizErrorCode.PasswordPolicyViolation => "AUTH_PASSWORD_POLICY",
        BizErrorCode.PasswordChangeRequired => "AUTH_PASSWORD_CHANGE_REQUIRED",
        BizErrorCode.LegacyPasswordResetRequired => "AUTH_LEGACY_PASSWORD_RESET_REQUIRED",
        BizErrorCode.DatabaseInitFailed => "SYS_DATABASE_INIT_FAILED",
        BizErrorCode.MigrationFailed => "SYS_MIGRATION_FAILED",
        BizErrorCode.BackupVerificationFailed => "SYS_BACKUP_VERIFICATION_FAILED",
        BizErrorCode.BackupRestoreFailed => "SYS_BACKUP_RESTORE_FAILED",
        _ => "POS_UNKNOWN_ERROR"
    };
}
