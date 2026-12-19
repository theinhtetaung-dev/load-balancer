namespace LoadBalancer.WebAPI1.Services;

public class ServerStateService
{
    private readonly object _stateLock = new object();
    private bool _isHealthy = true;
    private int _delayMs;

    public bool IsHealthy
    {
        get
        {
            lock (_stateLock)
            {
                return _isHealthy;
            }
        }
    }

    public void SetHealth(bool isHealthy)
    {
        lock (_stateLock)
        {
            _isHealthy = isHealthy;
        }
    }

    public void SetDelay(int delayMs)
    {
        lock (_stateLock)
        {
            _delayMs = delayMs;
        }
    }

    public (bool IsHealthy, int DelayMs) GetCurrentState()
    {
        lock (_stateLock)
        {
            return (_isHealthy, _delayMs);
        }
    }
}
