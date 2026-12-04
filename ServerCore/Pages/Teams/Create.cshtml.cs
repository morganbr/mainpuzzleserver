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
    [AllowAnonymous]
    public class CreateModel : EventSpecificPageModel
    {
        public CreateModel(PuzzleServerContext serverContext, UserManager<IdentityUser> userManager) : base(serverContext, userManager)
        {
        }

        public async Task<IActionResult> OnGetAsync()
        {
            if (LoggedInUser == null)
            {
                return Challenge();
            }

            if ((EventRole != EventRole.play && EventRole != EventRole.admin)
                || IsNotAllowedInInternEvent()
                || (EventRole == EventRole.admin && !await LoggedInUser.IsAdminForEvent(_context, Event)))
            {
                return Forbid();
            }

            if (EventRole == EventRole.play && GetTeamId().Result != -1)
            {
                return NotFound("You are already on a team and cannot create a new one.");
            }

            if (!Event.IsTeamRegistrationActive && EventRole != EventRole.admin)
            {
                return NotFound();
            }

            return Page();
        }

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

        public async Task<IActionResult> OnPostAsync()
        {
            if (LoggedInUser == null)
            {
                return Challenge();
            }

            if (EventRole != EventRole.play && EventRole != EventRole.admin)
            {
                return NotFound();
            }

            if ((EventRole == EventRole.admin && !await LoggedInUser.IsAdminForEvent(_context, Event))
                || (EventRole != EventRole.admin && IsNotAllowedInInternEvent()))
            {
                return Forbid();
            }

            if (!Event.IsTeamRegistrationActive && EventRole != EventRole.admin)
            {
                return NotFound();
            }

            if (EventRole != EventRole.admin && await (from member in _context.TeamMembers
                       where member.Member == LoggedInUser &&
                       member.Team.Event == Event
                       select member).AnyAsync())
            {
                return NotFound("You are already on a team. Leave that team before creating a new one.");
            }

            // Ignore and do not validate fields that this event's form does not render.
            if (!Event.AllowsRemoteTeams)
            {
                Input.IsRemoteTeam = false;
                ModelState.Remove("Input.IsRemoteTeam");
            }
            if (Event.IsRemote || (Event.IsInternEvent && EventRole != EventRole.admin))
            {
                Input.CustomRoom = null;
                ModelState.Remove("Input.CustomRoom");
            }
            if (Event.IsRemote)
            {
                Input.PrimaryPhoneNumber = null;
                Input.SecondaryPhoneNumber = null;
                ModelState.Remove("Input.PrimaryPhoneNumber");
                ModelState.Remove("Input.SecondaryPhoneNumber");
            }

            if (string.IsNullOrWhiteSpace(Input.PrimaryContactEmail))
            {
                ModelState.AddModelError("Input.PrimaryContactEmail", "An email is required.");
            }
            else if (!MailHelper.IsValidEmail(Input.PrimaryContactEmail))
            {
                ModelState.AddModelError("Input.PrimaryContactEmail", "This email address is not valid.");
            }

            Input.Name = TeamHelper.UnicodeSanitizeTeamName(Input.Name ?? string.Empty);
            if (string.IsNullOrWhiteSpace(Input.Name))
            {
                ModelState.AddModelError("Input.Name", "Team names cannot be left blank.");
            }

            if (TeamHelper.IsTeamNameTaken(_context, Event.ID, Input.Name))
            {
                ModelState.AddModelError("Input.Name", "Another team has this name.");
            }

            if (!ModelState.IsValid)
            {
                return Page();
            }

            if (EventRole != EventRole.admin && await _context.Teams.Where((t) => t.Event == Event && !t.IsRemoteTeam).CountAsync() >= Event.MaxNumberOfLocalTeams)
            {
                return NotFound("Local team registration is full. No further local teams may be created at the present time.");
            }

            if (EventRole != EventRole.admin && await _context.Teams.Where((t) => t.Event == Event && t.IsRemoteTeam).CountAsync() >= Event.MaxNumberOfRemoteTeams)
            {
                return NotFound("Remote team registration is full. No further remote teams may be created at the present time.");
            }

            if (EventRole != EventRole.admin && await _context.Teams.Where((t) => t.Event == Event).CountAsync() >= Event.MaxNumberOfTeams)
            {
                return NotFound("Registration is full. No further teams may be created at the present time.");
            }

            int? idToAdd = null;
            if (EventRole == EventRole.play)
            {
                idToAdd = LoggedInUser.ID;
            }
            // Only UI-editable fields enter the new entity. Protected scalars and
            // navigation properties retain their defaults; the helper generates the password.
            Team team = new Team
            {
                Name = Input.Name,
                CustomRoom = Input.CustomRoom,
                PrimaryContactEmail = Input.PrimaryContactEmail,
                PrimaryPhoneNumber = Input.PrimaryPhoneNumber,
                SecondaryPhoneNumber = Input.SecondaryPhoneNumber,
                IsRemoteTeam = Event.AllowsRemoteTeams && Input.IsRemoteTeam,
                IsLookingForTeammates = Input.IsLookingForTeammates,
                Bio = Input.Bio
            };
            await TeamHelper.CreateTeamAsync(_context, team, Event, idToAdd);

            int teamId = await GetTeamId();
            if (EventRole == ModelBases.EventRole.play)
            {
                return RedirectToPage("./Details", new { teamId = teamId });
            }
            return RedirectToPage("./Index");
        }
    }
}