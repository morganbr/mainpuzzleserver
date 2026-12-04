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

namespace ServerCore.Pages.Teams
{
    [Authorize(Policy = "IsEventAdminOrPlayerOnTeam")]
    public class EditModel : EventSpecificPageModel
    {
        public EditModel(PuzzleServerContext serverContext, UserManager<IdentityUser> userManager) : base(serverContext, userManager)
        {
        }

        public Team Team { get; set; }

        [BindProperty]
        public TeamInput Input { get; set; } = new TeamInput();

        public class TeamInput
        {
            [Required, MaxLength(100)]
            public string Name { get; set; }
            [MaxLength(200)]
            public string CustomRoom { get; set; }
            [Required, MaxLength(500)]
            public string PrimaryContactEmail { get; set; }
            [Phone, MaxLength(20)]
            public string PrimaryPhoneNumber { get; set; }
            [Phone, MaxLength(20)]
            public string SecondaryPhoneNumber { get; set; }
            public bool IsRemoteTeam { get; set; }
            public bool IsLookingForTeammates { get; set; }
            [MaxLength(500)]
            public string Bio { get; set; }
        }

        private bool isEditingAsAdmin;

        private async Task<IActionResult> LoadAuthorizedTeamAsync(int teamId)
        {
            Team = await _context.Teams.FirstOrDefaultAsync(t => t.ID == teamId && t.EventID == Event.ID);
            if (Team == null)
            {
                return NotFound();
            }
            if (LoggedInUser == null)
            {
                return Challenge();
            }

            bool isAdmin = await LoggedInUser.IsAdminForEvent(_context, Event);
            isEditingAsAdmin = EventRole == EventRole.admin && isAdmin;
            if ((EventRole == EventRole.admin && !isAdmin)
                || (!isAdmin && !await _context.TeamMembers.AnyAsync(m =>
                    m.Team.ID == Team.ID && m.Team.EventID == Event.ID && m.Member.ID == LoggedInUser.ID)))
            {
                return Forbid();
            }
            return null;
        }

        public async Task<IActionResult> OnGetAsync([FromRoute] int teamId)
        {
            IActionResult failure = await LoadAuthorizedTeamAsync(teamId);
            if (failure != null)
            {
                return failure;
            }
            Input = new TeamInput
            {
                Name = Team.Name,
                CustomRoom = Team.CustomRoom,
                PrimaryContactEmail = Team.PrimaryContactEmail,
                PrimaryPhoneNumber = Team.PrimaryPhoneNumber,
                SecondaryPhoneNumber = Team.SecondaryPhoneNumber,
                IsRemoteTeam = Team.IsRemoteTeam,
                IsLookingForTeammates = Team.IsLookingForTeammates,
                Bio = Team.Bio
            };
            return Page();
        }

        public async Task<IActionResult> OnPostAsync([FromRoute] int teamId)
        {
            IActionResult failure = await LoadAuthorizedTeamAsync(teamId);
            if (failure != null)
            {
                return failure;
            }

            // Gate conditional fields using persisted state, just as the GET form does.
            bool canEditLocalFields = !Event.IsRemote && !Team.IsRemoteTeam;
            bool canEditRoom = canEditLocalFields && (!Event.IsInternEvent || isEditingAsAdmin);
            bool canEditRemote = Event.AllowsRemoteTeams && (!Event.LockChangesToRemoteStatus || isEditingAsAdmin);
            if (!CanChangeTeamName())
            {
                Input.Name = Team.Name;
                ModelState.Remove("Input.Name");
            }
            if (!canEditRoom)
            {
                Input.CustomRoom = Team.CustomRoom;
                ModelState.Remove("Input.CustomRoom");
            }
            if (!canEditLocalFields)
            {
                Input.PrimaryPhoneNumber = Team.PrimaryPhoneNumber;
                Input.SecondaryPhoneNumber = Team.SecondaryPhoneNumber;
                ModelState.Remove("Input.PrimaryPhoneNumber");
                ModelState.Remove("Input.SecondaryPhoneNumber");
            }
            if (!canEditRemote)
            {
                Input.IsRemoteTeam = Team.IsRemoteTeam;
                ModelState.Remove("Input.IsRemoteTeam");
            }

            if (string.IsNullOrWhiteSpace(Input.PrimaryContactEmail))
            {
                ModelState.AddModelError("Input.PrimaryContactEmail", "An email is required.");
            }
            else if (!MailHelper.IsValidEmail(Input.PrimaryContactEmail))
            {
                ModelState.AddModelError("Input.PrimaryContactEmail", "This email address is not valid.");
            }

            if (CanChangeTeamName())
            {
                Input.Name = TeamHelper.UnicodeSanitizeTeamName(Input.Name ?? string.Empty);
                if (string.IsNullOrWhiteSpace(Input.Name))
                {
                    ModelState.AddModelError("Input.Name", "Team names cannot be left blank.");
                }
                else if (Input.Name != Team.Name && TeamHelper.IsTeamNameTaken(_context, Event.ID, Input.Name))
                {
                    ModelState.AddModelError("Input.Name", "Another team has this name.");
                }
            }

            if (!ModelState.IsValid)
            {
                return Page();
            }

            // Update only allowed properties on the tracked, authorized entity.
            // Password, hint coins, disqualification and navigation graph are untouched.
            if (CanChangeTeamName()) Team.Name = Input.Name;
            if (canEditRoom) Team.CustomRoom = Input.CustomRoom;
            if (canEditLocalFields)
            {
                Team.PrimaryPhoneNumber = Input.PrimaryPhoneNumber;
                Team.SecondaryPhoneNumber = Input.SecondaryPhoneNumber;
            }
            if (canEditRemote) Team.IsRemoteTeam = Input.IsRemoteTeam;
            Team.PrimaryContactEmail = Input.PrimaryContactEmail;
            Team.IsLookingForTeammates = Input.IsLookingForTeammates;
            Team.Bio = Input.Bio;

            try
            {
                await _context.SaveChangesAsync();
            }
            catch (DbUpdateConcurrencyException)
            {
                if (!TeamExists(Team.ID))
                {
                    return NotFound();
                }
                else
                {
                    throw;
                }
            }

            return RedirectToPage("./Details", new { eventId = Event.ID, eventRole = EventRole, teamId = Team.ID });
        }

        public bool CanChangeTeamName()
        {
            return isEditingAsAdmin || Event.CanChangeTeamName;
        }

        private bool TeamExists(int teamId)
        {
            return _context.Teams.Any(e => e.ID == teamId && e.EventID == Event.ID);
        }
    }
}
