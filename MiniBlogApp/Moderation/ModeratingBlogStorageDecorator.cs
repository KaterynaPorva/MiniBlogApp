using System.Collections.Generic;
using MiniBlogApp.Models;
using MiniBlogApp.Services;
using MiniBlogApp.States;
using MiniBlogApp.Strategies;

namespace MiniBlogApp.Moderation
{
    /**
     * @class ModeratingBlogStorageDecorator
     * @brief ПАТЕРН DECORATOR: відправляє нові та відредаговані пости на модерацію.
     * @details Ще один шар «матрьошки» сховища: Moderating -> Logging -> CachedProxy -> Concurrent.
     * Сторінки, бот-симулятор і фасад не змінювалися — вони й далі працюють з IBlogStorage.
     */
    public sealed class ModeratingBlogStorageDecorator : IBlogStorage
    {
        private readonly IBlogStorage _inner;
        private readonly ModerationQueue _queue;

        public ModeratingBlogStorageDecorator(IBlogStorage inner, ModerationQueue queue)
        {
            _inner = inner;
            _queue = queue;
        }

        public Post AddPost(Post post)
        {
            if (post.State is DraftState)
            {
                post.SubmitForReview(); // Draft -> Moderation
            }

            var added = _inner.AddPost(post);
            if (added.State is ModerationState)
            {
                _queue.Enqueue(added.Id);
            }
            return added;
        }

        public Post? UpdatePost(int id, string title, string content)
        {
            var post = _inner.UpdatePost(id, title, content);
            if (post == null) return null;

            lock (post)
            {
                // Змінений текст треба перевірити знову, навіть якщо пост уже був опублікований.
                if (post.State is PublishedState) post.Reject();       // Published -> Draft
                if (post.State is DraftState) post.SubmitForReview();  // Draft -> Moderation
                post.Moderation = null;
            }

            _queue.Enqueue(post.Id);
            return post;
        }

        // --- Решта методів просто делегуються ---

        public List<Post> Posts => _inner.Posts;
        public void DeletePost(int id) => _inner.DeletePost(id);
        public IEnumerable<Post> GetAllPosts() => _inner.GetAllPosts();
        public IEnumerable<Post> GetAllPosts(IPostSortStrategy sortStrategy) => _inner.GetAllPosts(sortStrategy);
        public IEnumerable<Post> GetPostsByUser(string username) => _inner.GetPostsByUser(username);
        public Post? GetPostById(int id) => _inner.GetPostById(id);
        public void AddLike(int postId, string username) => _inner.AddLike(postId, username);
        public void RemoveLike(int postId, string username) => _inner.RemoveLike(postId, username);
        public void AddComment(int postId, string author, string text) => _inner.AddComment(postId, author, text);
        public void AddReply(int postId, int parentCommentId, string author, string text) =>
            _inner.AddReply(postId, parentCommentId, author, text);
    }
}
