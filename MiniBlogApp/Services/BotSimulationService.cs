using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.DependencyInjection;
using MiniBlogApp.Models;

namespace MiniBlogApp.Services
{
    public class BotSimulationService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly Random _random = new Random();

        // Використовуємо IServiceProvider, щоб безпечно діставати сервіси у фоновому потоці
        public BotSimulationService(IServiceProvider serviceProvider)
        {
            _serviceProvider = serviceProvider;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            // Даємо серверу 3 секунди на повний запуск перед тим, як боти почнуть діяти
            await Task.Delay(3000, stoppingToken);

            while (!stoppingToken.IsCancellationRequested)
            {
                using (var scope = _serviceProvider.CreateScope())
                {
                    // Отримуємо наше потокобезпечне сховище ("матрьошку")
                    var storage = scope.ServiceProvider.GetRequiredService<IBlogStorage>();

                    // 1. З ймовірністю 25% створюємо новий пост (іноді з математикою!)
                    if (_random.Next(100) < 25)
                    {
                        CreateRandomPost(storage);
                    }

                    // 2. З ймовірністю 80% генеруємо спам-активність (лайки/коментарі)
                    if (_random.Next(100) < 80)
                    {
                        SimulateActivity(storage);
                    }
                }

                // Боти "сплять" від 2 до 5 секунд перед наступною дією
                // (Для відео це ідеальна швидкість, щоб цифри швидко росли)
                await Task.Delay(_random.Next(2000, 5000), stoppingToken);
            }
        }

        private void CreateRandomPost(IBlogStorage storage)
        {
            var postTypes = new[] { "звичайний", "математичний", "короткий" };
            string type = postTypes[_random.Next(postTypes.Length)];

            Post newPost = new Post
            {
                Author = $"Bot_{_random.Next(1, 100)}",
                CreatedAt = DateTime.Now
            };

            if (type == "математичний")
            {
                newPost.Title = "Математична задача від Бота 🤖";
                newPost.Content = "Спробуйте розв'язати це завдання з підготовки до НМТ:\n\nОбчисліть інтеграл: $$\\int_0^2 x^2 dx$$\n\nАбо просто знайдіть дискримінант: $D = b^2 - 4ac$.";
            }
            else if (type == "звичайний")
            {
                newPost.Title = $"Цікавий факт №{_random.Next(1000, 9999)}";
                newPost.Content = "Привіт! Це автоматично згенерований пост. Моє завдання — перевіряти систему на стабільність під час паралельних записів! 🚀";
            }
            else
            {
                newPost.Title = "Просто тест";
                newPost.Content = "Перевірка зв'язку.";
            }

            storage.AddPost(newPost);
        }

        private void SimulateActivity(IBlogStorage storage)
        {
            // Беремо всі існуючі пости
            var posts = storage.GetAllPosts().ToList();
            if (!posts.Any()) return;

            // Вибираємо випадковий пост для атаки лайками та коментарями
            var randomPost = posts[_random.Next(posts.Count)];

            // Бот ставить лайк
            if (_random.Next(100) < 70) // 70% ймовірність
            {
                storage.AddLike(randomPost.Id, $"LikerBot_{_random.Next(1, 999)}");
            }

            // Бот пише коментар
            if (_random.Next(100) < 50) // 50% ймовірність
            {
                var comments = new[] { "Дуже цікаво!", "Згоден на 100%", "Супер пост 🔥", "Не зрозумів формулу :(" };
                string randomComment = comments[_random.Next(comments.Length)];

                storage.AddComment(randomPost.Id, $"CommentBot_{_random.Next(1, 999)}", randomComment);
            }
        }
    }
}