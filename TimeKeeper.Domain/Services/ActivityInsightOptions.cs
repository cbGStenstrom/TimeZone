namespace TimeKeeper.Domain.Services;

/// <summary>
///  Identifies how the API key is presented to the language model endpoint.
/// </summary>
public enum LlmAuthStyle
{
    /// <summary>
    ///  Sends <c>Authorization: Bearer {ApiKey}</c> (GitHub Models, OpenAI).
    /// </summary>
    Bearer = 0,

    /// <summary>
    ///  Sends the key in the header named by <see cref="ActivityInsightOptions.ApiKeyHeaderName"/>
    ///  (Azure OpenAI uses <c>api-key</c>).
    /// </summary>
    ApiKeyHeader = 1
}

/// <summary>
///  Settings bound from the <c>ActivityInsight</c> configuration section.
/// </summary>
/// <remarks>
///  Switching provider (GitHub Models, OpenAI, Azure OpenAI) only requires changing
///  <see cref="Endpoint"/>, <see cref="Model"/>, <see cref="ApiKey"/> and, for Azure,
///  <see cref="AuthStyle"/>. Never commit <see cref="ApiKey"/>.
/// </remarks>
public class ActivityInsightOptions
{
    #region constants

    /// <summary>
    ///  The configuration section name.
    /// </summary>
    public const string SectionName = "ActivityInsight";

    #endregion constants

    #region properties

    /// <summary>
    ///  Gets or sets extra headers sent with every request.
    /// </summary>
    public Dictionary<string, string> AdditionalHeaders { get; set; } = new()
    {
        ["Accept"] = "application/json",
        ["X-GitHub-Api-Version"] = "2022-11-28"
    };

    /// <summary>
    ///  Gets or sets the API key or token. Supply through User Secrets or an environment variable.
    /// </summary>
    public string? ApiKey { get; set; }

    /// <summary>
    ///  Gets or sets the header used when <see cref="AuthStyle"/> is
    ///  <see cref="LlmAuthStyle.ApiKeyHeader"/>.
    /// </summary>
    public string ApiKeyHeaderName { get; set; } = "api-key";

    /// <summary>
    ///  Gets or sets how the API key is sent.
    /// </summary>
    public LlmAuthStyle AuthStyle { get; set; } = LlmAuthStyle.Bearer;

    /// <summary>
    ///  Gets or sets whether the feature is enabled.
    /// </summary>
    public bool Enabled { get; set; } = true;

    /// <summary>
    ///  Gets or sets the chat completions endpoint.
    /// </summary>
    public string Endpoint { get; set; } = "https://models.github.ai/inference/chat/completions";

    /// <summary>
    ///  Gets or sets whether accomplishment free text is sent to the model. Opt-in.
    /// </summary>
    public bool IncludeAccomplishments { get; set; } = false;

    /// <summary>
    ///  Gets or sets the maximum number of accomplishments sent.
    /// </summary>
    public int MaxAccomplishments { get; set; } = 20;

    /// <summary>
    ///  Gets or sets the maximum number of tokens the model may return.
    /// </summary>
    public int MaxOutputTokens { get; set; } = 1000;

    /// <summary>
    ///  Gets or sets the number of retries for HTTP 429, 5xx and transient failures.
    /// </summary>
    public int MaxRetries { get; set; } = 1;

    /// <summary>
    ///  Gets or sets the maximum number of work items sent.
    /// </summary>
    public int MaxWorkItems { get; set; } = 15;

    /// <summary>
    ///  Gets or sets the model identifier.
    /// </summary>
    public string Model { get; set; } = "openai/gpt-4o-mini";

    /// <summary>
    ///  Gets or sets the activity type names treated as time away (PTO, holidays).
    /// </summary>
    public List<string> NonWorkActivityTypeNames { get; set; } = ["PTO", "Holiday"];

    /// <summary>
    ///  Gets or sets a descriptive provider name used in logs.
    /// </summary>
    public string Provider { get; set; } = "GitHubModels";

    /// <summary>
    ///  Gets or sets the sampling temperature.
    /// </summary>
    public double Temperature { get; set; } = 0.2;

    /// <summary>
    ///  Gets or sets the request timeout in seconds.
    /// </summary>
    public int TimeoutSeconds { get; set; } = 30;

    #endregion properties
}
