using System.ComponentModel.DataAnnotations;

namespace L12.Worker;

public sealed class FolderWatchOptions
{
    public const string SectionName = "FolderWatch";

    [Required] public string Path { get; set; } = ".";
    [Range(1, 3600)] public int IntervalSeconds { get; set; } = 10;
}

// Exercise 4: validated options. Remove "From" from appsettings.json and the app refuses to start.
public sealed class EmailOptions
{
    public const string SectionName = "Email";

    [Required] public string SmtpHost { get; set; } = "";
    [Range(1, 65535)] public int Port { get; set; } = 587;
    [Required, EmailAddress] public string From { get; set; } = "";
}
