using System.Threading;
using System.Threading.Tasks;

namespace MiniBlogApp.Moderation
{
    /**
     * @interface IContentModerator
     * @brief ПАТЕРН STRATEGY: алгоритм модерації контенту.
     * @details Реалізації: KeywordContentModerator (правила), ClaudeContentModerator (LLM),
     * ResilientContentModerator (декоратор з fallback). Решта системи знає лише про цей інтерфейс,
     * тому провайдера LLM можна замінити, не чіпаючи сховище, сторінки чи стани поста.
     */
    public interface IContentModerator
    {
        Task<ModerationResult> ModerateAsync(string title, string content, CancellationToken cancellationToken = default);
    }
}
