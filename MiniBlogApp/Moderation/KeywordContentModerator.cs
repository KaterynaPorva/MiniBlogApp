using System;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace MiniBlogApp.Moderation
{
    /**
     * @class KeywordContentModerator
     * @brief Детермінований модератор на правилах.
     * @details Працює без мережі й безкоштовно. Використовується, коли LLM вимкнено,
     * немає API-ключа або LLM не відповіла (fallback у ResilientContentModerator).
     */
    public sealed class KeywordContentModerator : IContentModerator
    {
        public const string SourceName = "keywords";

        private static readonly (string Category, string Reason, string[] Phrases)[] Rules =
        {
            ("scam", "Схоже на шахрайство: запит платіжних даних або «легкий заробіток».", new[]
            {
                "номер картки", "cvv", "cvc", "пін-код", "пин-код", "pin-код", "термін дії картки",
                "переказ на картку", "заробіток без вкладень", "гарантований прибуток", "подвою ваші гроші",
            }),
            ("spam", "Схоже на рекламу або спам.", new[]
            {
                "казино", "casino", "ставки на спорт", "букмекер", "купи підписників", "промокод на депозит",
            }),
            ("hate", "Мова ворожнечі або образи.", new[]
            {
                "ненавиджу всіх", "смерть усім",
            }),
        };

        private static readonly Regex CardNumber = new(@"\b(?:\d[ -]?){16}\b", RegexOptions.Compiled);
        private static readonly Regex Link = new(@"https?://", RegexOptions.Compiled | RegexOptions.IgnoreCase);

        public Task<ModerationResult> ModerateAsync(string title, string content, CancellationToken cancellationToken = default)
        {
            var text = $"{title}\n{content}";
            var lower = text.ToLowerInvariant();

            foreach (var rule in Rules)
            {
                var hit = rule.Phrases.FirstOrDefault(p => lower.Contains(p, StringComparison.Ordinal));
                if (hit != null)
                {
                    return Task.FromResult(ModerationResult.Reject(rule.Category, $"{rule.Reason} (знайдено: «{hit}»)", SourceName));
                }
            }

            if (CardNumber.IsMatch(text))
            {
                return Task.FromResult(ModerationResult.Reject("scam", "Пост містить щось схоже на номер банківської картки.", SourceName));
            }

            if (Link.Matches(text).Count > 3)
            {
                return Task.FromResult(ModerationResult.Reject("spam", "Забагато посилань — схоже на спам.", SourceName));
            }

            return Task.FromResult(ModerationResult.Approve("Заборонених шаблонів не знайдено.", SourceName));
        }
    }
}
