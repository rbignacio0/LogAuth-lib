namespace LogAuth.Client.Sample;

public sealed class SupabaseOAuthOptions
{
    public string Url { get; set; } = string.Empty;

    public string AnonKey { get; set; } = string.Empty;

    public string CallbackUrl { get; set; } = string.Empty;
}
