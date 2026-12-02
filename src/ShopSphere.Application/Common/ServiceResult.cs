namespace ShopSphere.Application.Common;

// A simple "result" object that every service method returns.
// Succeeded = true  -> Data has the answer.
// Succeeded = false -> Errors has the reasons.
public class ServiceResult
{
    public bool Succeeded { get; set; }

    public List<string> Errors { get; set; } = new();

    public static ServiceResult Success()
    {
        return new ServiceResult { Succeeded = true };
    }

    public static ServiceResult Failure(params string[] errors)
    {
        return new ServiceResult { Succeeded = false, Errors = errors.ToList() };
    }
}

public class ServiceResult<T> : ServiceResult
{
    public T? Data { get; set; }

    public static ServiceResult<T> Success(T data)
    {
        return new ServiceResult<T> { Succeeded = true, Data = data };
    }

    public static new ServiceResult<T> Failure(params string[] errors)
    {
        return new ServiceResult<T> { Succeeded = false, Errors = errors.ToList() };
    }
}
