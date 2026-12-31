using CommunityToolkit.Mvvm.ComponentModel;
using Hinkelstein.App.Foundation;
using Hinkelstein.Core.Importing;

namespace Hinkelstein.App.Databases;

public sealed partial class ImportOption(ImportCandidate candidate, Action noteChoice) : ObservableObject
{
    public ImportCandidate Candidate => candidate;

    public string Title => candidate.Title.Length > 0 ? candidate.Title : Texts.Get("entry.untitled");

    public string Detail => string.Join(" · ", new[] { candidate.Group, candidate.UserName }.Where(text => text.Length > 0));

    [ObservableProperty]
    public partial bool IsChosen { get; set; } = true;

    public bool Matches(string search) =>
        search.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => $"{candidate.Title} {this.Detail}".Contains(word, StringComparison.CurrentCultureIgnoreCase));

    partial void OnIsChosenChanged(bool value) => noteChoice();
}
