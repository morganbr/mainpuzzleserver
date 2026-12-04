using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServerCore.DataModel;
using ServerCore.Helpers;
using ServerCore.ModelBases;

namespace ServerCore.Pages.Player
{
    // An empty Authorize attribute requires that the person is signed in but sets no other requirements
    [Authorize]
    public class CreateModel : EventSpecificPageModel
    {

        public CreateModel(PuzzleServerContext serverContext, UserManager<IdentityUser> userManager) : base(serverContext, userManager)
        {
        }

        public async Task<IActionResult> OnGet()
        {
            if (LoggedInUser == null)
            {
                return Forbid();
            }

            // If the player already has a profile for this event but ended up here we need to kick them over to details instead
            PlayerInEvent player = await (from p in _context.PlayerInEvent
                                          where p.PlayerId == LoggedInUser.ID &&
                                          p.EventId == Event.ID
                                          select p).FirstOrDefaultAsync();


            // Immediately create the PlayerInEvent and redirect if the event doesn't require specific information from the player
            if (!EventHelper.EventRequiresActivePlayerRegistration(Event))
            {
               player = await  EventHelper.RegisterPlayerForEvent(_context, Event, LoggedInUser);
            }

            if (player != null)
            {
                return RedirectToPage("/Teams/Signup");
            }

            return Page();
        }

        [BindProperty]
        public RegistrationInput PlayerInEvent { get; set; } = new RegistrationInput();

        public class RegistrationInput
        {
            public bool IsRemote { get; set; }
            public string Lunch { get; set; }

            [MaxLength(500)]
            public string LunchModifications { get; set; }

            [MaxLength(20)]
            public string ShirtSize { get; set; }
        }

        // To protect from overposting attacks, see https://aka.ms/RazorPagesCRUD
        public async Task<IActionResult> OnPostAsync()
        {
            if (LoggedInUser == null)
            {
                return Forbid();
            }

            if (await _context.PlayerInEvent.AnyAsync(p => p.EventId == Event.ID && p.PlayerId == LoggedInUser.ID))
            {
                return RedirectToPage("/Teams/Signup");
            }

            bool hasLunch = Event.HasIndividualLunch && !string.IsNullOrWhiteSpace(Event.LunchOptions);
            if (hasLunch && !Event.LunchOptions.Split(';')
                .Where(option => !string.IsNullOrWhiteSpace(option))
                .Any(option => option.Split(':')[0].Trim().Trim('"') == PlayerInEvent.Lunch))
            {
                ModelState.AddModelError("PlayerInEvent.Lunch", "Please select a valid lunch option.");
            }

            if (!ModelState.IsValid)
            {
                return Page();
            }

            var registration = new PlayerInEvent
            {
                EventId = Event.ID,
                PlayerId = LoggedInUser.ID,
                IsRemote = Event.AllowsRemotePlayers && PlayerInEvent.IsRemote,
                ShirtSize = Event.HasTShirts ? PlayerInEvent.ShirtSize : null,
                Lunch = hasLunch ? PlayerInEvent.Lunch : null,
                LunchModifications = hasLunch ? PlayerInEvent.LunchModifications : null
            };

            _context.PlayerInEvent.Add(registration);
            await _context.SaveChangesAsync();

            return RedirectToPage("/Teams/Signup");
        }
    }
}
