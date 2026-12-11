namespace MessageFlow.Core.Localization;

/// <summary>
/// Labels added in 1.0.12 (smart Bible search, free page, backgrounds and themes), kept together
/// so each one is written in English, French and Kiswahili side by side. They are merged into the
/// three language tables; the coverage test checks that no key is missing in any language.
/// </summary>
public static class UiStrings1012
{
    public static IReadOnlyDictionary<string, string> English { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // ---- Smart Bible search ----
        ["BibleScope_All"] = "All Bible",
        ["BibleScope_OT"] = "Old Testament",
        ["BibleScope_NT"] = "New Testament",
        ["BibleScope_Book"] = "Book: {0}",
        ["BibleScope_Chapter"] = "Chapter: {0}",
        ["Tip_BibleScope"] = "Where to look for the words",
        ["Bible_DidYouMean"] = "Did you mean: {0}?",
        ["Tip_BibleDidYouMean"] = "Search this instead",
        ["Status_SmartBibleResults"] = "{0} in {1} ({2} ms).",
        ["Status_SmartBibleWidened"] = "Nothing in {0}: results from the whole Bible.",
        ["Status_BibleIndexBuilding"] = "Preparing the Bible word search (first time only)...",
        ["Bible_RecentSearches"] = "Recent searches",
        ["Bible_BackToResults"] = "Back to results",
        ["Tip_BibleBackToResults"] = "Show the search results again",
        ["Bible_SearchHitHint"] = "Click: open the chapter · Enter: project",
        ["BibleFind_Label"] = "Find in this chapter",
        ["BibleFind_Status"] = "{0} of {1}",
        ["BibleFind_NoMatch"] = "No match",
        ["Tip_BibleFind"] = "Enter: next · Shift+Enter: previous · Esc: close",
        ["Tip_BibleFindPrevious"] = "Previous match (Shift+Enter)",
        ["Tip_BibleFindNext"] = "Next match (Enter)",
        ["Tip_BibleFindClose"] = "Close the find bar (Esc)",
    };

    public static IReadOnlyDictionary<string, string> French { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // ---- Recherche biblique intelligente ----
        ["BibleScope_All"] = "Toute la Bible",
        ["BibleScope_OT"] = "Ancien Testament",
        ["BibleScope_NT"] = "Nouveau Testament",
        ["BibleScope_Book"] = "Livre : {0}",
        ["BibleScope_Chapter"] = "Chapitre : {0}",
        ["Tip_BibleScope"] = "Où chercher les mots",
        ["Bible_DidYouMean"] = "Vouliez-vous dire : {0} ?",
        ["Tip_BibleDidYouMean"] = "Rechercher plutôt ceci",
        ["Status_SmartBibleResults"] = "{0} dans {1} ({2} ms).",
        ["Status_SmartBibleWidened"] = "Rien dans {0} : résultats dans toute la Bible.",
        ["Status_BibleIndexBuilding"] = "Préparation de la recherche de mots dans la Bible (première fois seulement)...",
        ["Bible_RecentSearches"] = "Recherches récentes",
        ["Bible_BackToResults"] = "Retour aux résultats",
        ["Tip_BibleBackToResults"] = "Afficher de nouveau les résultats de la recherche",
        ["Bible_SearchHitHint"] = "Clic : ouvrir le chapitre · Entrée : projeter",
        ["BibleFind_Label"] = "Rechercher dans ce chapitre",
        ["BibleFind_Status"] = "{0} sur {1}",
        ["BibleFind_NoMatch"] = "Aucune correspondance",
        ["Tip_BibleFind"] = "Entrée : suivant · Maj+Entrée : précédent · Échap : fermer",
        ["Tip_BibleFindPrevious"] = "Correspondance précédente (Maj+Entrée)",
        ["Tip_BibleFindNext"] = "Correspondance suivante (Entrée)",
        ["Tip_BibleFindClose"] = "Fermer la barre de recherche (Échap)",
    };

    public static IReadOnlyDictionary<string, string> Swahili { get; } = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        // ---- Utafutaji mahiri wa Biblia ----
        ["BibleScope_All"] = "Biblia yote",
        ["BibleScope_OT"] = "Agano la Kale",
        ["BibleScope_NT"] = "Agano Jipya",
        ["BibleScope_Book"] = "Kitabu: {0}",
        ["BibleScope_Chapter"] = "Sura: {0}",
        ["Tip_BibleScope"] = "Mahali pa kutafuta maneno",
        ["Bible_DidYouMean"] = "Ulimaanisha: {0}?",
        ["Tip_BibleDidYouMean"] = "Tafuta hiki badala yake",
        ["Status_SmartBibleResults"] = "{0} katika {1} ({2} ms).",
        ["Status_SmartBibleWidened"] = "Hakuna katika {0}: matokeo kutoka Biblia yote.",
        ["Status_BibleIndexBuilding"] = "Inaandaa utafutaji wa maneno ya Biblia (mara ya kwanza tu)...",
        ["Bible_RecentSearches"] = "Utafutaji wa hivi karibuni",
        ["Bible_BackToResults"] = "Rudi kwenye matokeo",
        ["Tip_BibleBackToResults"] = "Onyesha tena matokeo ya utafutaji",
        ["Bible_SearchHitHint"] = "Bofya: fungua sura · Enter: onyesha",
        ["BibleFind_Label"] = "Tafuta katika sura hii",
        ["BibleFind_Status"] = "{0} kati ya {1}",
        ["BibleFind_NoMatch"] = "Hakuna kinacholingana",
        ["Tip_BibleFind"] = "Enter: inayofuata · Shift+Enter: iliyotangulia · Esc: funga",
        ["Tip_BibleFindPrevious"] = "Kinacholingana kilichotangulia (Shift+Enter)",
        ["Tip_BibleFindNext"] = "Kinacholingana kinachofuata (Enter)",
        ["Tip_BibleFindClose"] = "Funga upau wa kutafuta (Esc)",
    };

    /// <summary>Returns <paramref name="table"/> with <paramref name="additions"/> added.</summary>
    public static IReadOnlyDictionary<string, string> Merge(
        IDictionary<string, string> table,
        IReadOnlyDictionary<string, string> additions)
    {
        foreach (var pair in additions)
        {
            table[pair.Key] = pair.Value;
        }

        return (IReadOnlyDictionary<string, string>)table;
    }
}
