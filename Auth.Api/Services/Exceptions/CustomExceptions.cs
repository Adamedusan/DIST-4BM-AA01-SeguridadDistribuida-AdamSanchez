using System;

namespace Auth.Api.Services.Exceptions;

public class ServiceTimeoutException : Exception
{
    public string ServiceName { get; }

    public ServiceTimeoutException(string serviceName, string message) : base(message)
    {
        ServiceName = serviceName;
    }

    public ServiceTimeoutException(string serviceName, string message, Exception innerException) 
        : base(message, innerException)
    {
        ServiceName = serviceName;
    }
}

public class ServiceUnavailableException : Exception
{
    public string ServiceName { get; }
    public int? StatusCode { get; }

    public ServiceUnavailableException(string serviceName, string message, int? statusCode = null) 
        : base(message)
    {
        ServiceName = serviceName;
        StatusCode = statusCode;
    }

    public ServiceUnavailableException(string serviceName, string message, Exception innerException, int? statusCode = null) 
        : base(message, innerException)
    {
        ServiceName = serviceName;
        StatusCode = statusCode;
    }
}

public class BusinessRuleException : Exception
{
    public BusinessRuleException(string message) : base(message)
    {
    }
}
