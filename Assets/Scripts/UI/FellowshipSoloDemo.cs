using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

public sealed partial class FellowshipSoloDemo : MonoBehaviour
{
    private const int Population = 6;
    private const int PairsPerRequest = 4;
    private const int HistoryLimit = 12;
    internal const int MessageLimit = 600;

    [SerializeField] private PoltiCharacterGenerator generator;
    [SerializeField] private VillagerAIGenerator bios;
    [SerializeField] private PortraitRenderer portraitPrefab;

    private readonly Dictionary<int, List<AiChatMessage>> histories = new();
    private readonly Dictionary<int, string> drafts = new();
    private readonly List<AiConversation> transcripts = new();
    private readonly List<AiCharacterPair> pendingPairs = new();
    private readonly HashSet<int> fallbackProfiles = new();
    private List<VillagerData> characters = new();
    private FellowshipSoloView view;
    private VillagerData player;
    private VillagerData selected;
    private AiConversation evidence;
    private bool profilesPending;
    private bool evidencePending;
    private bool evidenceOpened;
    private bool replyPending;
    private int profileCount;
    private int? retryingProfile;
    private int FallbackCount => fallbackProfiles.Count;
    private string profileError;
    private string evidenceError;

    private bool Busy => profilesPending || retryingProfile.HasValue || evidencePending || replyPending;

    private void Start()
    {
        view = new FellowshipSoloView(transform, portraitPrefab, SendMessage);
        view.Restart.onClick.AddListener(GenerateVillage);
        view.TakeRole.onClick.AddListener(ChoosePlayer);
        view.RetryProfile.onClick.AddListener(RetryProfile);
        view.OpenEvidence.onClick.AddListener(OpenArchives);
        view.RetryEvidence.onClick.AddListener(GenerateEvidence);
        view.QuestionFirst.onClick.AddListener(() => PrepareQuestion(evidence.a, evidence.b));
        view.QuestionSecond.onClick.AddListener(() => PrepareQuestion(evidence.b, evidence.a));
        view.ShowProfile(null);
        view.ShowPlayer(null);
        RefreshControls();
        RefreshEvidence();

        if (generator == null || bios == null || bios.aiClient == null)
        {
            view.Status.text = "Les composants de génération de la scène sont incomplets.";
            view.Restart.interactable = false;
            StartBenchmarkIfRequested(sceneReady: false);
            return;
        }

        generator.OnGenerationFailed += OnVillageFailed;
        bios.OnVillagersGenerationStarted += OnProfilesStarted;
        bios.OnVillagerGenerationStarted += OnProfileStarted;
        bios.OnVillagerGenerated += OnProfileGenerated;
        bios.OnVillagerGenerationFailed += OnProfileFailed;
        bios.OnGenerationComplete += OnProfilesReady;
        StartBenchmarkIfRequested(sceneReady: true);
    }

    private void OnDestroy()
    {
        if (generator != null)
            generator.OnGenerationFailed -= OnVillageFailed;
        if (bios != null)
        {
            bios.OnVillagersGenerationStarted -= OnProfilesStarted;
            bios.OnVillagerGenerationStarted -= OnProfileStarted;
            bios.OnVillagerGenerated -= OnProfileGenerated;
            bios.OnVillagerGenerationFailed -= OnProfileFailed;
            bios.OnGenerationComplete -= OnProfilesReady;
        }
    }

    private void GenerateVillage()
    {
        if (Busy)
            return;

        profilesPending = true;
        player = selected = null;
        evidence = null;
        profileCount = 0;
        fallbackProfiles.Clear();
        profileError = evidenceError = null;
        evidenceOpened = false;
        characters.Clear();
        histories.Clear();
        drafts.Clear();
        transcripts.Clear();
        pendingPairs.Clear();
        view.Draft = "";
        view.Status.text = "Création du village et de ses relations…";
        view.ChatStatus.text = "";
        view.ShowPlayer(null);
        view.ShowProfile(null);
        view.ShowChat("");
        RefreshDirectory();
        RefreshControls();
        RefreshEvidence();
        try
        {
            generator.GenerateCharacters(Population, HasInvestigationPairs);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
            OnVillageFailed("La création du village a échoué.");
        }
    }

    private void OnVillageFailed(string error)
    {
        profilesPending = false;
        view.Status.text = $"{error} Tu peux relancer la création.";
        RefreshControls();
    }

    private void OnProfilesStarted(List<VillagerData> villagers) => profileCount = villagers.Count;

    private void OnProfileStarted(int position) => view.Status.text = $"Rédaction de la fiche {position + 1} sur {profileCount}…";

    private void OnProfileFailed(int index, string error)
    {
        fallbackProfiles.Add(index);
        profileError = error;
    }

    private void OnProfilesReady(List<VillagerData> villagers)
    {
        if (villagers.Count < 3)
        {
            OnVillageFailed("Le village contient trop peu d’habitants.");
            return;
        }

        characters = villagers.OrderBy(character => character.index).ToList();
        profilesPending = false;
        ShowProfileStatus();
        SelectCharacter(characters[0]);
    }

    private void ShowProfileStatus()
    {
        view.Status.text = FallbackCount == 0
            ? "Choisis le personnage que tu vas incarner."
            : $"Fiches de secours utilisées : {FallbackCount}. {profileError ?? "Sélectionne une fiche de secours pour relancer sa bio."}";
    }

    private void RetryProfile()
    {
        if (Busy || player != null || selected == null || !fallbackProfiles.Contains(selected.index))
            return;

        int position = bios.villagers.FindIndex(character => character.index == selected.index);
        if (position < 0)
            return;

        retryingProfile = selected.index;
        profileError = null;
        fallbackProfiles.Remove(selected.index);
        RefreshControls();
        RefreshDirectory();
        bios.GenerateVillagerAt(position);
    }

    private void OnProfileGenerated(int position, VillagerData character)
    {
        if (retryingProfile != character.index)
            return;

        retryingProfile = null;
        ShowProfileStatus();
        SelectCharacter(character);
    }

    private static bool HasInvestigationPairs(List<CharacterConstraints> roster)
    {
        return roster.SelectMany(character => character.Relations
                .Where(relation => relation.CharacterTarget != null && relation.CharacterTarget.Index != character.Index)
                .Select(relation => CanonicalPair(character.Index, relation.CharacterTarget.Index)))
            .Distinct().Take(2).Count() == 2;
    }

    private void ChoosePlayer()
    {
        if (Busy || player != null || selected == null)
            return;

        player = selected;
        view.ShowPlayer(player.name);
        pendingPairs.AddRange(GetRelatedPairs(player.index));
        SelectCharacter(characters.First(character => character.index != player.index));
        view.Status.text = "Discute avec les habitants et consulte les archives de l’enquête.";
        if (pendingPairs.Count > 0)
            GenerateEvidence();
        else
            RefreshEvidence();
    }

    private List<AiCharacterPair> GetRelatedPairs(int playerIndex)
    {
        var knownIndices = characters.Select(character => character.index).ToHashSet();
        var graph = characters.SelectMany(character => character.relatedVillagerIndices
            .Where(other => other != character.index && knownIndices.Contains(other))
            .Select(other => CanonicalPair(character.index, other))).Distinct().ToList();
        var pairs = graph.Where(pair => pair.Item1 != playerIndex && pair.Item2 != playerIndex).ToList();
        if (pairs.Count == 0)
        {
            // All remaining relations pass through the player, who gives two NPCs a topic in common.
            int[] neighbors = graph.Select(pair => pair.Item1 == playerIndex ? pair.Item2 : pair.Item1)
                .OrderBy(index => index).Take(2).ToArray();
            if (neighbors.Length == 2)
                pairs.Add(CanonicalPair(neighbors[0], neighbors[1]));
        }

        return pairs.OrderBy(pair => pair.Item1).ThenBy(pair => pair.Item2)
            .Select(pair => new AiCharacterPair { a = pair.Item1, b = pair.Item2 }).ToList();
    }

    private static (int, int) CanonicalPair(int a, int b) => a < b ? (a, b) : (b, a);

    private void GenerateEvidence()
    {
        if (Busy || pendingPairs.Count == 0)
            return;
        evidencePending = true;
        evidenceError = null;
        RefreshControls();
        RefreshEvidence();
        StartCoroutine(GenerateEvidenceBatches());
    }

    private IEnumerator GenerateEvidenceBatches()
    {
        while (pendingPairs.Count > 0)
        {
            List<AiCharacterPair> batch = pendingPairs.Take(PairsPerRequest).ToList();
            VillagerData[] participants = characters.Where(character =>
                batch.Any(pair => pair.a == character.index || pair.b == character.index)).ToArray();
            AiResult<List<AiConversation>> result = null;
            yield return bios.aiClient.GenerateConversations(participants, batch, response => result = response);
            if (result?.Success != true || !ValidTranscripts(batch, result.Value))
            {
                evidenceError = result?.Error ?? "Le relais a renvoyé un lot d’échanges incomplet.";
                break;
            }

            foreach (AiConversation conversation in result.Value)
            {
                conversation.aName = CharacterName(conversation.a);
                conversation.bName = CharacterName(conversation.b);
                transcripts.Add(conversation);
            }
            pendingPairs.RemoveRange(0, batch.Count);
            RefreshEvidence();
        }

        evidencePending = false;
        RefreshControls();
        RefreshEvidence();
    }

    private static bool ValidTranscripts(List<AiCharacterPair> batch, List<AiConversation> generated)
    {
        if (generated == null || generated.Count != batch.Count)
            return false;

        var expected = batch.Select(pair => CanonicalPair(pair.a, pair.b)).ToHashSet();
        foreach (AiConversation conversation in generated)
        {
            if (conversation == null || !expected.Remove(CanonicalPair(conversation.a, conversation.b)) ||
                conversation.messages == null || conversation.messages.Count < 2 || conversation.messages.Count > 8 ||
                conversation.messages.Any(message => message == null || string.IsNullOrWhiteSpace(message.text) ||
                    (message.senderIndex != conversation.a && message.senderIndex != conversation.b)) ||
                !conversation.messages.Any(message => message.senderIndex == conversation.a) ||
                !conversation.messages.Any(message => message.senderIndex == conversation.b))
                return false;
        }

        return true;
    }

    private void SelectCharacter(VillagerData character)
    {
        if (replyPending || retryingProfile.HasValue || character == player)
            return;

        if (player != null && selected != null && selected != player)
            drafts[selected.index] = view.Draft;
        selected = character;
        view.Draft = drafts.TryGetValue(character.index, out string draft) ? draft : "";
        view.ChatStatus.text = "";
        view.ShowProfile(character);
        RefreshDirectory();
        RefreshControls();
        RefreshChat();
    }

    private void SendMessage()
    {
        string text = view.Draft.Trim();
        if (Busy || player == null || selected == null || string.IsNullOrWhiteSpace(text))
            return;
        if (text.Length > MessageLimit)
        {
            view.ChatStatus.text = $"Raccourcis ton message à {MessageLimit} caractères maximum.";
            return;
        }

        replyPending = true;
        lastReplyMilliseconds = null;
        view.Draft = "";
        view.ChatStatus.text = $"{selected.name} écrit…";
        var outgoing = new AiChatMessage { senderIndex = player.index, text = text };
        RefreshDirectory();
        RefreshControls();
        RefreshChat(outgoing);
        StartCoroutine(GenerateReply(selected, outgoing));
    }

    private IEnumerator GenerateReply(VillagerData npc, AiChatMessage outgoing)
    {
        if (!histories.TryGetValue(npc.index, out List<AiChatMessage> history))
            histories.Add(npc.index, history = new List<AiChatMessage>());

        AiChatMessage[] recent = history.Skip(Math.Max(0, history.Count - HistoryLimit)).ToArray();
        AiConversation[] memories = transcripts.Where(item => item.a == npc.index || item.b == npc.index).ToArray();
        double started = Time.realtimeSinceStartupAsDouble;
        AiResult<string> result = null;
        yield return bios.aiClient.GenerateReply(npc, player, recent, memories, outgoing.text, response => result = response);
        double elapsed = Time.realtimeSinceStartupAsDouble - started;
        if (result?.Success == true)
        {
            lastReplyMilliseconds = elapsed * 1000;
            Debug.Log($"[Fellowship] Réponse IA en {lastReplyMilliseconds:0} ms.");
            float displayDelay = Mathf.Clamp(0.65f + 0.012f * outgoing.text.Length + 0.021f * result.Value.Length, 0.8f, 3.8f);
            if (elapsed < displayDelay)
                yield return new WaitForSecondsRealtime((float)(displayDelay - elapsed));

            history.Add(outgoing);
            history.Add(new AiChatMessage { senderIndex = npc.index, text = result.Value });
            view.ChatStatus.text = "";
        }
        else
        {
            RecordBenchmarkReplyFailure(result);
            view.Draft = outgoing.text;
            view.ChatStatus.text = result?.Error ?? "La réponse est indisponible. Tu peux renvoyer ton message.";
        }

        replyPending = false;
        RefreshDirectory();
        RefreshControls();
        RefreshChat();
        view.FocusComposer();
    }

    private void OpenArchives()
    {
        if (transcripts.Count == 0)
            return;
        evidenceOpened = true;
        evidence = transcripts[0];
        RefreshEvidence();
    }

    private void PrepareQuestion(int subject, int other)
    {
        if (Busy)
            return;
        SelectCharacter(characters.Find(character => character.index == subject));
        view.Draft = $"De quoi avez-vous parlé avec {CharacterName(other)} ?";
        view.FocusComposer();
    }

    private void RefreshDirectory()
    {
        view.BeginDirectory();
        foreach (VillagerData character in characters)
        {
            if (character != player)
                view.AddCharacter(character.name, character == selected, !replyPending && !retryingProfile.HasValue,
                    () => SelectCharacter(character));
        }
    }

    private void RefreshControls()
    {
        view.ShowRestart(characters.Count == 0 && !profilesPending);
        view.Restart.interactable = !Busy;
        view.TakeRole.gameObject.SetActive(player == null && selected != null);
        view.TakeRole.interactable = !Busy;
        view.RetryProfile.gameObject.SetActive(player == null && selected != null &&
            (fallbackProfiles.Contains(selected.index) || retryingProfile == selected.index));
        view.RetryProfile.interactable = !Busy;
        view.SetComposerEnabled(player != null && selected != null && !Busy);
        view.QuestionFirst.interactable = view.QuestionSecond.interactable = !Busy;
        view.RetryEvidence.interactable = !Busy;
    }

    private void RefreshChat(AiChatMessage outgoing = null)
    {
        if (player == null)
        {
            view.ShowChat("");
            return;
        }

        histories.TryGetValue(selected.index, out List<AiChatMessage> history);
        IEnumerable<AiChatMessage> messages = history ?? Enumerable.Empty<AiChatMessage>();
        if (outgoing != null)
            messages = messages.Append(outgoing);
        view.ShowChat(string.Join("\n\n", messages.Select(message =>
            $"{(message.senderIndex == player.index ? "Toi" : selected.name)}\n{message.text}")));
    }

    private void RefreshEvidence()
    {
        view.BeginEvidence(evidenceOpened);
        view.OpenEvidence.gameObject.SetActive(!evidenceOpened && transcripts.Count > 0 && !evidencePending);
        view.RetryEvidence.gameObject.SetActive(evidenceError != null);
        if (player == null)
            view.EvidenceStatus.text = "";
        else if (evidenceError != null)
            view.EvidenceStatus.text = evidenceError;
        else if (evidencePending)
            view.EvidenceStatus.text = $"Échanges rédigés : {transcripts.Count} sur {transcripts.Count + pendingPairs.Count}…";
        else if (transcripts.Count == 0)
            view.EvidenceStatus.text = "Aucun échange entre les PNJ liés dans cette partie.";
        else
            view.EvidenceStatus.text = $"Échanges disponibles : {transcripts.Count}";

        if (evidenceOpened)
        {
            foreach (AiConversation item in transcripts)
            {
                view.AddEvidence($"{item.aName} / {item.bName}", item == evidence, () =>
                {
                    evidence = item;
                    RefreshEvidence();
                });
            }
        }

        view.ShowQuestions(evidence?.aName, evidence?.bName);
        view.ShowTranscript(evidence == null ? "" : string.Join("\n\n", evidence.messages.Select(message =>
            $"{(message.senderIndex == evidence.a ? evidence.aName : evidence.bName)}\n{message.text}")));
    }

    private string CharacterName(int index) => characters.Find(character => character.index == index).name;
}
