using System;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ServerCore.DataModel;
using ServerCore.ModelBases;

namespace ServerCore.Pages.Swag
{
    [Authorize(Policy = "IsRegisteredForEvent")]
    public class SwagRegisterModel : EventSpecificPageModel
    {
        public SwagRegisterModel(PuzzleServerContext serverContext, UserManager<IdentityUser> userManager) : base(serverContext, userManager)
        {
        }

        [BindProperty]
        public LunchInput PlayerInEvent { get; set; } = new LunchInput();

        public class LunchInput
        {
            public string Lunch { get; set; }

            [MaxLength(500)]
            public string LunchModifications { get; set; }
        }

        public async Task<IActionResult> OnGetAsync()
        {
            if (!Event.HasIndividualLunch || string.IsNullOrWhiteSpace(Event.LunchOptions))
            {
                return RedirectToPage("/EventSpecific/Index");
            }

            if (LoggedInUser == null)
            {
                return Forbid();
            }

            var registration = await _context.PlayerInEvent
                .FirstOrDefaultAsync(m => m.EventId == Event.ID && m.PlayerId == LoggedInUser.ID);

            if (registration != null)
            {
                PlayerInEvent = new LunchInput
                {
                    Lunch = registration.Lunch,
                    LunchModifications = registration.LunchModifications
                };
            }

            return Page();
        }

        public async Task<IActionResult> OnPostAsync()
        {
            if (LoggedInUser == null)
            {
                return Forbid();
            }

            if (!Event.HasIndividualLunch || string.IsNullOrWhiteSpace(Event.LunchOptions) ||
                DateTime.UtcNow > Event.TeamMiscDataChangeEnd)
            {
                return Forbid();
            }

            if (!Event.LunchOptions.Split(';')
                .Where(option => !string.IsNullOrWhiteSpace(option))
                .Any(option => option.Split(':')[0].Trim().Trim('"') == PlayerInEvent.Lunch))
            {
                ModelState.AddModelError("PlayerInEvent.Lunch", "Please select a valid lunch option.");
            }

            if (!ModelState.IsValid)
            {
                return Page();
            }

            PlayerInEvent editableSwag = await _context.PlayerInEvent
                .FirstOrDefaultAsync(m => m.EventId == Event.ID && m.PlayerId == LoggedInUser.ID);

            if (editableSwag == null)
            {
                editableSwag = new PlayerInEvent
                {
                    PlayerId = LoggedInUser.ID,
                    EventId = Event.ID
                };
                _context.PlayerInEvent.Add(editableSwag);
            }

            editableSwag.Lunch = PlayerInEvent.Lunch;
            editableSwag.LunchModifications = PlayerInEvent.LunchModifications;

            await _context.SaveChangesAsync();

            return RedirectToPage("/EventSpecific/Index");
        }
    }
}