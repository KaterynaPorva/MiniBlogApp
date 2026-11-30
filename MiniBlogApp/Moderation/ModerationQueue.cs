using System.Collections.Generic;
using System.Threading;
using System.Threading.Channels;

namespace MiniBlogApp.Moderation
{
    /**
     * @class ModerationQueue
     * @brief Потокобезпечна черга ID постів, що чекають на модерацію (Producer/Consumer).
     * @details Producer — ModeratingBlogStorageDecorator (новий або відредагований пост).
     * Consumer — ModerationBackgroundService. Завдяки черзі HTTP-запит створення поста
     * не чекає на відповідь LLM, а пости обробляються по одному (природний rate limit).
     */
    public sealed class ModerationQueue
    {
        private readonly Channel<int> _channel = Channel.CreateUnbounded<int>(
            new UnboundedChannelOptions { SingleReader = true });

        private int _pending;

        /** Скільки постів зараз у черзі. */
        public int PendingCount => Volatile.Read(ref _pending);

        public void Enqueue(int postId)
        {
            if (_channel.Writer.TryWrite(postId))
            {
                Interlocked.Increment(ref _pending);
            }
        }

        public async IAsyncEnumerable<int> ReadAllAsync([System.Runtime.CompilerServices.EnumeratorCancellation] CancellationToken cancellationToken = default)
        {
            await foreach (var id in _channel.Reader.ReadAllAsync(cancellationToken))
            {
                Interlocked.Decrement(ref _pending);
                yield return id;
            }
        }
    }
}
