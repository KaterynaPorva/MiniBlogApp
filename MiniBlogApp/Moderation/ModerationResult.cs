using System;

namespace MiniBlogApp.Moderation
{
    /**
     * @brief Рішення модерації для одного поста.
     * @param Approved true — пост можна публікувати.
     * @param Category Категорія порушення ("ok", "spam", "scam", "hate", ...).
     * @param Reason Коротке пояснення українською (показується автору).
     * @param Source Хто ухвалив рішення: "llm", "keywords" або "keywords (fallback)".
     */
    public sealed record ModerationResult(bool Approved, string Category, string Reason, string Source)
    {
        public DateTime ModeratedAt { get; init; } = DateTime.Now;

        public static ModerationResult Approve(string reason, string source) =>
            new(true, "ok", reason, source);

        public static ModerationResult Reject(string category, string reason, string source) =>
            new(false, category, reason, source);
    }
}
