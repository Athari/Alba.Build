using System.ComponentModel.DataAnnotations;
using System.Security;

namespace Alba.Build.Logging.Cli;

[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
internal class ValidPathAttribute : ValidationAttribute
{
    public bool Exists { get; set; } = false;
    public bool IsAccessible { get; set; } = false;
    public bool IsFile { get; set; } = false;
    public bool IsDirectory { get; set; } = false;

    protected override ValidationResult? IsValid(object? value, ValidationContext? context)
    {
        var path = $"{value}";
        if (path.Length == 0)
            return ValidationResult.Success;

        var (_, error) = TryGet(() => Path.GetFullPath(path));
        if (error != null)
            return error;

        if (!Exists && !IsAccessible && !IsFile && !IsDirectory)
            return ValidationResult.Success;

        (var attr, error) = TryGet(() => (FileAttributes?)File.GetAttributes(path));
        if (error != null)
            return error;

        if (IsFile && attr?.HasFlag(FileAttributes.Directory) == true)
            return Error("Path {0} is not a file.");
        if (IsDirectory && attr?.HasFlag(FileAttributes.Directory) == false)
            return Error("Path {0} is not a directory.");

        return ValidationResult.Success;

        [StringFormatMethod(nameof(format))]
        ValidationResult Error(string format) => new(string.Format(format, value != null ? $"\"{value}\"" : "null"));

        (T?, ValidationResult?) TryGet<T>(Func<T> fn)
        {
            try {
                return (fn(), null);
            }
            catch (Exception ex) {
                if (HandleException(ex) is { } err)
                    return (default, err);
            }
            return default;
        }

        ValidationResult? HandleException(Exception ex)
        {
            switch (ex) {
                case ArgumentException or ArgumentNullException or NotSupportedException:
                    return Error("Path {0} is invalid.");
                case PathTooLongException:
                    return Error("Path {0} is too long.");
                case FileNotFoundException or DirectoryNotFoundException:
                    if (Exists)
                        return Error("Path {0} not found.");
                    break;
                case SecurityException or UnauthorizedAccessException or IOException:
                    if (IsAccessible)
                        return Error("Path {0} cannot be accessed.");
                    break;
            }
            return null;
        }
    }
}