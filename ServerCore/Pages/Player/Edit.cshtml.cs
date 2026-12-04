using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServerCore.DataModel;
using ServerCore.ModelBases;

namespace ServerCore.Pages.Player
{
    // An empty Authorize attribute requires that the person is signed in but sets no other requirements
    [Authorize]
    public class EditModel : EventSpecificPageModel
    {
        public EditModel(PuzzleServerContext serverContext, UserManager<IdentityUser> manager) : base(serverContext, manager)
        {
        }

        [BindProperty]
        public RegistrationInput PlayerInEvent { get; set; } = new RegistrationInput();

        public class RegistrationInput
        {
            public int ID { get; set; }
            public bool IsRemote { get; set; }
            public string Lunch { get; set; }

            [MaxLength(500)]
            public string LunchModifications { get; set; }

            [MaxLength(20)]
            public string ShirtSize { get; set; }
        }

        public async Task<IActionResult> OnGetAsync(int? id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var registration = await _context.PlayerInEvent
                .FirstOrDefaultAsync(m => m.ID == id && m.EventId == Event.ID);

            if (registration == null)
            {
                return NotFound();
            }

            if (LoggedInUser == null ||
                (LoggedInUser.ID != registration.PlayerId && !await LoggedInUser.IsAdminForEvent(_context, Event)))
            {
                return Forbid();
            }

            PlayerInEvent = new RegistrationInput
            {
                ID = registration.ID,
                IsRemote = registration.IsRemote,
                Lunch = registration.Lunch,
                LunchModifications = registration.LunchModifications,
                ShirtSize = registration.ShirtSize
            };
            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            var registration = await _context.PlayerInEvent
                .FirstOrDefaultAsync(m => m.ID == PlayerInEvent.ID && m.EventId == Event.ID);
            if (registration == null)
            {
                return NotFound();
            }

            if (LoggedInUser == null ||
                (LoggedInUser.ID != registration.PlayerId && !await LoggedInUser.IsAdminForEvent(_context, Event)))
            {
                return Forbid();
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

            if (Event.AllowsRemotePlayers)
            {
                registration.IsRemote = PlayerInEvent.IsRemote;
            }
            if (Event.HasTShirts)
            {
                registration.ShirtSize = PlayerInEvent.ShirtSize;
            }
            if (hasLunch)
            {
                registration.Lunch = PlayerInEvent.Lunch;
                registration.LunchModifications = PlayerInEvent.LunchModifications;
            }

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!PlayerInEventExists(registration.ID))
                {
                    return NotFound();
                }
                throw;
            }

            return RedirectToPage("./Details", new { id = registration.ID });
        }

        private bool PlayerInEventExists(int id)
        {
            return _context.PlayerInEvent.Any(e => e.ID == id && e.EventId == Event.ID);
        }
    }
}
