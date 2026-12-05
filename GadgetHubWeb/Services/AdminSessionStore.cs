using System.Collections.Concurrent;

namespace GadgetHubWeb.Services
{
    public class AdminSessionStore
    {
        private static readonly TimeSpan Lifetime = TimeSpan.FromHours(8);
        private readonly ConcurrentDictionary<string, DateTime> _sessions = new();

        public string Create()
        {
            var sessionId = Guid.NewGuid().ToString("N") + Guid.NewGuid().ToString("N");
            _sessions[sessionId] = DateTime.UtcNow.Add(Lifetime);
            return sessionId;
        }

        public bool IsValid(string sessionId)
        {
            if (string.IsNullOrEmpty(sessionId) || !_sessions.TryGetValue(sessionId, out var expiresAt))
                return false;
            if (expiresAt > DateTime.UtcNow)
                return true;
            _sessions.TryRemove(sessionId, out _);
            return false;
        }

        public void Remove(string sessionId) => _sessions.TryRemove(sessionId, out _);
    }
}
