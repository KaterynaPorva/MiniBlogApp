using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace MiniBlogApp.Moderation
{
    /**
     * @class ModerationBackgroundService
     * @brief Фоновий consumer черги модерації.
     * @details Обробляє пости послідовно: помилка з одним постом не зупиняє обробку решти.
     */
    public sealed class ModerationBackgroundService : BackgroundService
    {
        private readonly ModerationQueue _queue;
        private readonly PostModerationProcessor _processor;
        private readonly ILogger<ModerationBackgroundService> _logger;

        public ModerationBackgroundService(ModerationQueue queue, PostModerationProcessor processor,
            ILogger<ModerationBackgroundService> logger)
        {
            _queue = queue;
            _processor = processor;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            await foreach (var postId in _queue.ReadAllAsync(stoppingToken))
            {
                try
                {
                    await _processor.ProcessAsync(postId, stoppingToken);
                }
                catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
                {
                    break;
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Не вдалося промодерувати пост {PostId}", postId);
                }
            }
        }
    }
}
