using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using MiniBlogApp.Models;
using MiniBlogApp.Moderation;
using MiniBlogApp.Services;
using MiniBlogApp.Strategies;
using ModelContextProtocol.Server;

namespace MiniBlogApp.Mcp
{
    /**
     * @class BlogMcpTools
     * @brief MCP-інструменти, через які AI-асистент може «читати» блог.
     * @details Усі інструменти лише читають дані (ReadOnly): асистент не може нічого змінити
     * чи видалити. Сервер працює в тому ж процесі, що й сайт, тому бачить ті самі in-memory дані.
     */
    [McpServerToolType]
    public sealed class BlogMcpTools
    {
        private readonly IBlogStorage _storage;
        private readonly IActivityLogger _activityLogger;
        private readonly ModerationQueue _moderationQueue;

        public BlogMcpTools(IBlogStorage storage, IActivityLogger activityLogger, ModerationQueue moderationQueue)
        {
            _storage = storage;
            _activityLogger = activityLogger;
            _moderationQueue = moderationQueue;
        }

        [McpServerTool(Name = "search_posts", ReadOnly = true, Idempotent = true)]
        [Description("Пошук опублікованих постів блогу за текстом у заголовку, тексті або імені автора.")]
        public IReadOnlyList<PostSummary> SearchPosts(
            [Description("Рядок пошуку. Порожній — усі пости.")] string? query = null,
            [Description("Сортування: \"date\" (новіші спочатку) або \"popular\" (за лайками).")] string sortBy = "date",
            [Description("Максимальна кількість результатів (1-50).")] int limit = 10)
        {
            IPostSortStrategy strategy = sortBy == "popular" ? new PopularitySortStrategy() : new DateSortStrategy();
            var posts = _storage.GetAllPosts(strategy).Where(p => p.IsVisibleInFeed);

            if (!string.IsNullOrWhiteSpace(query))
            {
                posts = posts.Where(p =>
                    p.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    p.Content.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                    p.Author.Contains(query, StringComparison.OrdinalIgnoreCase));
            }

            return posts.Take(Math.Clamp(limit, 1, 50)).Select(PostSummary.From).ToList();
        }

        [McpServerTool(Name = "get_post", ReadOnly = true, Idempotent = true)]
        [Description("Повний текст поста (Markdown), його статус модерації, лайки та дерево коментарів.")]
        public PostDetails? GetPost([Description("ID поста.")] int id)
        {
            var post = _storage.GetPostById(id);
            if (post == null || !post.IsVisibleInFeed) return null;

            return new PostDetails(
                PostSummary.From(post),
                post.Content,
                post.Likes.Select(l => l.Username).ToList(),
                post.Comments.Select(c => CommentNode.From(c)).ToList());
        }

        [McpServerTool(Name = "get_blog_stats", ReadOnly = true, Idempotent = true)]
        [Description("Статистика блогу: кількість постів, лайків і коментарів, найпопулярніші пости й найактивніші автори.")]
        public BlogStats GetBlogStats(
            [Description("Якщо задано — статистика лише для цього автора.")] string? author = null)
        {
            var posts = _storage.GetAllPosts().Where(p => p.IsVisibleInFeed);
            if (!string.IsNullOrWhiteSpace(author))
            {
                posts = posts.Where(p => p.Author.Equals(author, StringComparison.OrdinalIgnoreCase));
            }
            var list = posts.ToList();

            return new BlogStats(
                TotalPosts: list.Count,
                TotalLikes: list.Sum(p => p.Likes.Count),
                TotalComments: list.Sum(p => p.Comments.Sum(c => c.GetTotalCount())),
                TopPosts: list.OrderByDescending(p => p.Likes.Count).Take(5).Select(PostSummary.From).ToList(),
                TopAuthors: list.GroupBy(p => p.Author)
                    .Select(g => new AuthorStats(g.Key, g.Count(), g.Sum(p => p.Likes.Count)))
                    .OrderByDescending(a => a.Likes).Take(5).ToList());
        }

        [McpServerTool(Name = "get_activity_log", ReadOnly = true)]
        [Description("Останні записи журналу дій користувачів (нові пости, лайки, коментарі, рішення модерації).")]
        public IReadOnlyList<string> GetActivityLog(
            [Description("Скільки останніх записів повернути (1-100).")] int limit = 20) =>
            _activityLogger.GetLogs().Take(Math.Clamp(limit, 1, 100)).ToList();

        [McpServerTool(Name = "get_moderation_overview", ReadOnly = true)]
        [Description("Стан модерації: скільки постів у черзі та які пости відхилено з якою причиною.")]
        public ModerationOverview GetModerationOverview()
        {
            var all = _storage.GetAllPosts().ToList();
            var rejected = all
                .Where(p => p.Moderation is { Approved: false })
                .Select(p => new RejectedPost(p.Id, p.Title, p.Author, p.Moderation!.Category, p.Moderation.Reason, p.Moderation.Source))
                .ToList();

            return new ModerationOverview(
                QueueLength: _moderationQueue.PendingCount,
                Published: all.Count(p => p.Moderation is { Approved: true }),
                Rejected: rejected);
        }
    }

    // --- DTO: що саме бачить AI-асистент (без внутрішніх об'єктів моделі) ---

    public sealed record PostSummary(int Id, string Title, string Author, DateTime CreatedAt, int Likes, int Comments, string Status)
    {
        public static PostSummary From(Post p) => new(
            p.Id, p.Title, p.Author, p.CreatedAt, p.Likes.Count,
            p.Comments.Sum(c => c.GetTotalCount()), p.GetCurrentStatus());
    }

    public sealed record PostDetails(PostSummary Post, string ContentMarkdown, IReadOnlyList<string> LikedBy, IReadOnlyList<CommentNode> Comments);

    public sealed record CommentNode(string Author, string Text, IReadOnlyList<CommentNode> Replies)
    {
        public static CommentNode From(Composites.ICommentComponent component) => component switch
        {
            Comment c => new CommentNode(c.Author, c.Text, c.Replies.Select(From).ToList()),
            _ => new CommentNode("?", component.Display().Trim(), Array.Empty<CommentNode>()),
        };
    }

    public sealed record AuthorStats(string Author, int Posts, int Likes);

    public sealed record BlogStats(int TotalPosts, int TotalLikes, int TotalComments,
        IReadOnlyList<PostSummary> TopPosts, IReadOnlyList<AuthorStats> TopAuthors);

    public sealed record RejectedPost(int Id, string Title, string Author, string Category, string Reason, string Source);

    public sealed record ModerationOverview(int QueueLength, int Published, IReadOnlyList<RejectedPost> Rejected);
}
