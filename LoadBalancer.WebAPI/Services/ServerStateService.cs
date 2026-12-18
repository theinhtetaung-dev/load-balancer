namespace LoadBalancer.WebAPI.Services;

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

    public int DelayMs
    {
        get
        {
            lock (_stateLock)
            {
                return _delayMs;
            }
        }
    }

    public bool IsSlow
    {
        get { return DelayMs > 0; }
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

    public (bool IsHealthy, int DelayMs) GetSnapshot()
    {
        lock (_stateLock)
        {
            return (_isHealthy, _delayMs);
        }
    }
}
