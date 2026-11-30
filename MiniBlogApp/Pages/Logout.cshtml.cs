using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace MiniBlogApp.Pages
{
    /**
     * @class LogoutModel
     * @brief Вихід із системи: очищає сесію та повертає на головну.
     * @details Вихід виконується лише POST-запитом (з antiforgery-токеном),
     * щоб сторонній сайт не міг «розлогінити» користувача простим посиланням.
     */
    public class LogoutModel : PageModel
    {
        public IActionResult OnGet() => RedirectToPage("/Index");

        public IActionResult OnPost()
        {
            HttpContext.Session.Clear();
            return RedirectToPage("/Index");
        }
    }
}
