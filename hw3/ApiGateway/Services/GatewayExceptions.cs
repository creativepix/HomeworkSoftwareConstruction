namespace ApiGateway.Services;

public class InvalidSubmissionException : Exception
{
    public InvalidSubmissionException(string message) : base(message)
    {
    }
}

public class DownstreamNotFoundException : Exception
{
    public DownstreamNotFoundException(string message) : base(message)
    {
    }
}

public class DownstreamFailureException : Exception
{
    public DownstreamFailureException(string message) : base(message)
    {
    }
}

public class DownstreamUnavailableException : Exception
{
    public DownstreamUnavailableException(string message, Exception? inner = null)
        : base(message, inner)
    {
    }
}
