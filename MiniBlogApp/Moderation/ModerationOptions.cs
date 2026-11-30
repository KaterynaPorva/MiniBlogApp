using System;

namespace MiniBlogApp.Moderation
{
    /**
     * @brief Налаштування модерації (секція "Ai:Moderation" в appsettings.json).
     * @details API-ключ сюди НЕ входить: він береться з user-secrets ("Anthropic:ApiKey")
     * або зі змінної середовища ANTHROPIC_API_KEY.
     */
    public sealed class ModerationOptions
    {
        /** Чи використовувати LLM. Якщо false або ключа немає — працює лише KeywordContentModerator. */
        public bool UseLlm { get; set; } = true;

        /** Ідентифікатор моделі Claude. */
        public string Model { get; set; } = "claude-opus-5-5";

        /** Скільки секунд чекати на LLM, перш ніж перейти на fallback. */
        public int TimeoutSeconds { get; set; } = 30;

        /** Кількість автоматичних повторів SDK для 429/5xx/мережевих помилок. */
        public int MaxRetries { get; set; } = 1;

        /**
         * Автори з цими префіксами модеруються лише правилами, без виклику LLM.
         * За замовчуванням — боти з BotSimulationService, щоб вони не витрачали токени.
         */
        public string[] RulesOnlyAuthorPrefixes { get; set; } = { "Bot_" };

        public bool IsRulesOnlyAuthor(string author) =>
            Array.Exists(RulesOnlyAuthorPrefixes, p => author.StartsWith(p, StringComparison.OrdinalIgnoreCase));
    }
}
