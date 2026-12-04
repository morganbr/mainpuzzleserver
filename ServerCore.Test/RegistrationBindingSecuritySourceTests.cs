using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace ServerCore.Test
{
    // Source-level regression guards: the legacy test project has no ServerCore
    // reference and targets an incompatible runtime. These do not replace HTTP tests.
    [TestClass]
    public class RegistrationBindingSecuritySourceTests
    {
        [TestMethod]
        public void RegistrationDtosExposeOnlyFormFields()
        {
            AssertDto("Areas/Identity/Pages/Account/ExternalLogin.cshtml.cs", "RegistrationInput",
                "Name", "Email", "EmployeeAlias", "PhoneNumber", "VisibleToOthers");
            AssertDto("Pages/Player/Create.cshtml.cs", "RegistrationInput",
                "IsRemote", "Lunch", "LunchModifications", "ShirtSize");
            AssertDto("Pages/Player/Edit.cshtml.cs", "RegistrationInput",
                "ID", "IsRemote", "Lunch", "LunchModifications", "ShirtSize");
            AssertDto("Pages/Swag/Register.cshtml.cs", "LunchInput", "Lunch", "LunchModifications");
        }

        [TestMethod]
        public void PlayerEditScopesAndAuthorizesStoredRegistrationBeforeMutation()
        {
            string source = ReadSource("Pages/Player/Edit.cshtml.cs");
            StringAssert.Contains(source, "m.ID == id && m.EventId == Event.ID");
            StringAssert.Contains(source, "m.ID == PlayerInEvent.ID && m.EventId == Event.ID");
            string post = source.Substring(source.IndexOf("public async Task<IActionResult> OnPostAsync()", StringComparison.Ordinal));
            int ownershipCheck = post.IndexOf("LoggedInUser.ID != registration.PlayerId", StringComparison.Ordinal);
            int firstMutation = post.IndexOf("registration.IsRemote =", StringComparison.Ordinal);
            Assert.IsTrue(ownershipCheck >= 0 && firstMutation > ownershipCheck);
            Assert.IsFalse(source.Contains("EntityState.Modified"));
            Assert.IsFalse(source.Contains("registration.HintCoinCount ="));
            Assert.IsFalse(source.Contains("registration.HintCoinsUsed ="));
            StringAssert.Contains(post, "if (Event.AllowsRemotePlayers)");
            StringAssert.Contains(post, "if (Event.HasTShirts)");
            StringAssert.Contains(post, "Event.HasIndividualLunch && !string.IsNullOrWhiteSpace(Event.LunchOptions)");
        }

        [TestMethod]
        public void SwagPostChecksDeadlineAndOptionsBeforeSaving()
        {
            string source = ReadSource("Pages/Swag/Register.cshtml.cs");
            string post = source.Substring(source.IndexOf("public async Task<IActionResult> OnPostAsync()", StringComparison.Ordinal));
            StringAssert.Contains(post, "!Event.HasIndividualLunch || string.IsNullOrWhiteSpace(Event.LunchOptions)");
            int deadlineCheck = post.IndexOf("DateTime.UtcNow > Event.TeamMiscDataChangeEnd", StringComparison.Ordinal);
            int mutation = post.IndexOf("editableSwag.Lunch =", StringComparison.Ordinal);
            Assert.IsTrue(deadlineCheck >= 0 && mutation > deadlineCheck);
            StringAssert.Contains(post, "ModelState.AddModelError(\"PlayerInEvent.Lunch\"");
            StringAssert.Contains(post, "m.EventId == Event.ID && m.PlayerId == LoggedInUser.ID");
            Assert.IsFalse(post.Contains("EntityState.Modified"));
        }

        private static void AssertDto(string path, string dtoName, params string[] expectedProperties)
        {
            string source = ReadSource(path);
            int start = source.IndexOf("public class " + dtoName, StringComparison.Ordinal);
            Assert.IsTrue(start >= 0, "Missing input DTO in " + path);
            int open = source.IndexOf('{', start);
            int depth = 1;
            int end = open + 1;
            for (; end < source.Length && depth > 0; end++)
            {
                if (source[end] == '{') depth++;
                if (source[end] == '}') depth--;
            }
            string dto = source.Substring(open, end - open);
            string[] properties = Regex.Matches(dto, @"public\s+\w+\s+(\w+)\s*\{\s*get;")
                .Cast<Match>().Select(match => match.Groups[1].Value).ToArray();
            CollectionAssert.AreEquivalent(expectedProperties, properties);
            Assert.IsFalse(Regex.IsMatch(source, @"\[BindProperty\]\s*public\s+(PuzzleUser|PlayerInEvent)\s"));
        }

        private static string ReadSource(string relativePath)
        {
            for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory != null; directory = directory.Parent)
            {
                string path = Path.Combine(directory.FullName, "ServerCore", relativePath.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(path)) return File.ReadAllText(path);
            }
            Assert.Fail("Cannot locate repository source for " + relativePath);
            return null;
        }
    }
}