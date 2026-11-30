using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;

namespace MiniBlogApp.Moderation
{
    /**
     * @class ResilientContentModerator
     * @brief ПАТЕРН DECORATOR: додає тайм-аут і fallback до будь-якого IContentModerator.
     * @details Спочатку викликає основний модератор (LLM). Якщо він не встиг за відведений час
     * або впав з помилкою — рішення ухвалює резервний модератор (правила).
     * Тож недоступність зовнішнього API ніколи не блокує публікацію постів.
     */
    public sealed class ResilientContentModerator : IContentModerator
    {
        private readonly IContentModerator _primary;
        private readonly IContentModerator _fallback;
        private readonly TimeSpan _timeout;
        private readonly ILogger<ResilientContentModerator> _logger;

        public ResilientContentModerator(IContentModerator primary, IContentModerator fallback, TimeSpan timeout,
            ILogger<ResilientContentModerator> logger)
        {
            _primary = primary;
            _fallback = fallback;
            _timeout = timeout;
            _logger = logger;
        }

        public async Task<ModerationResult> ModerateAsync(string title, string content, CancellationToken cancellationToken = default)
        {
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(_timeout);

            try
            {
                return await _primary.ModerateAsync(title, content, timeoutCts.Token);
            }
            catch (Exception ex) when (!cancellationToken.IsCancellationRequested)
            {
                _logger.LogWarning(ex, "Основний модератор недоступний ({Error}), використовую fallback", ex.Message);

                var result = await _fallback.ModerateAsync(title, content, cancellationToken);
                return result with { Source = $"{result.Source} (fallback)" };
            }
        }
    }
}
