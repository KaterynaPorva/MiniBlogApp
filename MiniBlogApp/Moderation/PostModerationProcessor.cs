using System;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using MiniBlogApp.Services;
using MiniBlogApp.States;

namespace MiniBlogApp.Moderation
{
    /**
     * @class PostModerationProcessor
     * @brief Модерує один пост і переводить його у відповідний стан (патерн State).
     * @details ModerationState -> Approve() -> PublishedState, або Reject() -> DraftState
     * з поясненням у Post.Moderation. Рішення записується в журнал дій.
     */
    public sealed class PostModerationProcessor
    {
        private readonly IBlogStorage _storage;
        private readonly IContentModerator _moderator;
        private readonly KeywordContentModerator _rulesModerator;
        private readonly ModerationOptions _options;
        private readonly IActivityLogger _activityLogger;
        private readonly ILogger<PostModerationProcessor> _logger;

        public PostModerationProcessor(IBlogStorage storage, IContentModerator moderator,
            KeywordContentModerator rulesModerator, IOptions<ModerationOptions> options,
            IActivityLogger activityLogger, ILogger<PostModerationProcessor> logger)
        {
            _storage = storage;
            _moderator = moderator;
            _rulesModerator = rulesModerator;
            _options = options.Value;
            _activityLogger = activityLogger;
            _logger = logger;
        }

        public async Task ProcessAsync(int postId, CancellationToken cancellationToken = default)
        {
            var post = _storage.GetPostById(postId);
            if (post == null || post.State is not ModerationState) return;

            var title = post.Title;
            var content = post.Content;

            // Боти (і будь-які автори з RulesOnlyAuthorPrefixes) не витрачають токени LLM
            var moderator = _options.IsRulesOnlyAuthor(post.Author) ? _rulesModerator : _moderator;
            var result = await moderator.ModerateAsync(title, content, cancellationToken);

            lock (post)
            {
                // Поки модель думала, автор міг відредагувати пост — тоді в черзі вже є нова перевірка.
                if (post.State is not ModerationState || post.Title != title || post.Content != content) return;

                post.Moderation = result;
                if (result.Approved) post.Approve();
                else post.Reject();
            }

            _activityLogger.AddLog(new ModerationLogEntry(post.Author, title, result));
            _logger.LogInformation("Пост {PostId} {Decision} ({Source}): {Reason}",
                postId, result.Approved ? "схвалено" : "відхилено", result.Source, result.Reason);
        }
    }

    /** @brief Запис журналу про рішення модерації (Template Method з BaseLogEntry). */
    public sealed class ModerationLogEntry : BaseLogEntry
    {
        private readonly string _postTitle;
        private readonly ModerationResult _result;

        public ModerationLogEntry(string author, string postTitle, ModerationResult result) : base(author)
        {
            _postTitle = postTitle;
            _result = result;
        }

        protected override string GetActionName() =>
            _result.Approved ? "отримав схвалення модерації для поста" : "отримав відмову модерації для поста";

        protected override string GetActionDetails() =>
            $"«{_postTitle}» [{_result.Source}, {_result.Category}] {_result.Reason}";
    }
}
