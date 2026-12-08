namespace TimeKeeper.Domain.Exceptions;

/// <summary>
///  Raised by an LLM client when a request fails, times out, or returns unusable content.
/// </summary>
public class LlmClientException : Exception
{
    #region ctor

    /// <summary>
    ///  Initializes a new instance with a message.
    /// </summary>
    /// <param name="message">The error message.</param>
    public LlmClientException(string message) : base(message)
    {
    }

    /// <summary>
    ///  Initializes a new instance with a message and inner exception.
    /// </summary>
    /// <param name="message">The error message.</param>
    /// <param name="inner">The inner exception.</param>
    public LlmClientException(string message, Exception inner) : base(message, inner)
    {
    }

    #endregion ctor
}
