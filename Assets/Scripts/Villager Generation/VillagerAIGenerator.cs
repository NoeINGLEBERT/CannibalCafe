using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class VillagerAIGenerator : MonoBehaviour
{
    public OpenRouterChat aiClient;
    public List<VillagerData> villagers;

    public Action<List<VillagerData>> OnVillagersGenerationStarted;
    public Action<int> OnVillagerGenerationStarted;
    public Action<int, VillagerData> OnVillagerGenerated;
    public Action<int, string> OnVillagerGenerationFailed;
    public Action<List<VillagerData>> OnGenerationComplete;

    [SerializeField] private bool disableAI;

    public bool IsGenerating { get; private set; }

    public void GenerateVillagers(List<VillagerData> villagers)
    {
        StopAllCoroutines();
        this.villagers = villagers;
        IsGenerating = true;
        OnVillagersGenerationStarted?.Invoke(villagers);
        StartCoroutine(GenerateBatch(villagers));
    }

    public void GenerateVillagerAt(int index)
    {
        if (IsGenerating || villagers == null || index < 0 || index >= villagers.Count)
            return;

        IsGenerating = true;
        StartCoroutine(RegenerateVillager(index, villagers[index]));
    }

    private IEnumerator GenerateBatch(List<VillagerData> batch)
    {
        string relayError = null;
        for (int index = 0; index < batch.Count; index++)
        {
            VillagerData villager = batch[index];
            OnVillagerGenerationStarted?.Invoke(index);
            yield return GenerateBio(villager, relayError, error => relayError = error);
            OnVillagerGenerated?.Invoke(index, villager);
        }

        IsGenerating = false;
        OnGenerationComplete?.Invoke(batch);
    }

    private IEnumerator RegenerateVillager(int index, VillagerData villager)
    {
        OnVillagerGenerationStarted?.Invoke(index);
        yield return GenerateBio(villager, null, _ => { });
        IsGenerating = false;
        OnVillagerGenerated?.Invoke(index, villager);
    }

    private IEnumerator GenerateBio(VillagerData villager, string relayError, Action<string> markRelayUnavailable)
    {
        if (!disableAI && relayError == null)
        {
            AiResult<string> result = null;
            if (aiClient != null)
                yield return aiClient.GenerateBio(villager, response => result = response);

            if (result?.Success == true)
            {
                villager.bio = result.Value;
                yield break;
            }

            relayError = result?.Error ?? "Cette scène ne référence aucun client pour le relais IA.";
            Debug.LogWarning($"[VillagerAIGenerator] Bio request failed. {relayError}");
            if (result == null || result.RelayUnavailable)
                markRelayUnavailable(relayError);
        }

        if (string.IsNullOrWhiteSpace(villager.bio))
        {
            string occupation = string.IsNullOrWhiteSpace(villager.occupation)
                ? ""
                : $" Mon métier ? {villager.occupation}.";
            villager.bio = $"Je m’appelle {villager.name}.{occupation}";
        }

        if (!disableAI && relayError != null)
            OnVillagerGenerationFailed?.Invoke(villager.index, relayError);
    }

    private void OnDisable()
    {
        StopAllCoroutines();
        IsGenerating = false;
    }
}
