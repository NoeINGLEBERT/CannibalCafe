using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

public sealed partial class FellowshipSoloDemo
{
    private const int BenchmarkReplies = 30;
    private double? lastReplyMilliseconds;
    private BenchmarkReplyFailure benchmarkReplyFailure;

    private static readonly string[] BenchmarkQuestions =
    {
        "Quel est ton endroit préféré au village ?",
        "Qu’est-ce qui te plaît dans ton travail ?",
        "Tu as des nouvelles des autres habitants ?",
        "À qui demanderais-tu de l’aide au village ?",
        "Qu’est-ce que les gens comprennent mal à ton sujet ?",
        "Qu’aimerais-tu voir changer ici ?"
    };

    private void StartBenchmarkIfRequested(bool sceneReady)
    {
        if (Application.isEditor)
            return;

        string[] args = Environment.GetCommandLineArgs();
        int option = Array.IndexOf(args, "-fellowshipBenchmark");
        if (option < 0)
            return;
        if (option + 1 == args.Length || string.IsNullOrWhiteSpace(args[option + 1]) || args[option + 1].StartsWith("-", StringComparison.Ordinal))
        {
            Debug.LogError("[Fellowship] Donne un chemin JSON après -fellowshipBenchmark.");
            Application.Quit(2);
            return;
        }

        var result = new BenchmarkResult();
        if (!sceneReady)
        {
            FinishBenchmark(args[option + 1], result, "scene_unavailable");
            return;
        }

        view.BlockUserInput();
        StartCoroutine(RunBenchmark(args[option + 1], result));
    }

    private IEnumerator RunBenchmark(string output, BenchmarkResult result)
    {
        GenerateVillage();
        yield return new WaitWhile(() => profilesPending);
        result.profileCount = characters.Count;
        result.fallbackProfileCount = FallbackCount;
        if (characters.Count != Population || FallbackCount != 0)
        {
            FinishBenchmark(output, result, "profiles_failed");
            yield break;
        }

        VillagerData candidate = characters.Find(character => GetRelatedPairs(character.index).Count > 0);
        if (candidate == null)
        {
            FinishBenchmark(output, result, "no_polti_pairs");
            yield break;
        }

        SelectCharacter(candidate);
        ChoosePlayer();
        result.pairCount = pendingPairs.Count + transcripts.Count;
        yield return new WaitWhile(() => evidencePending);
        result.transcriptCount = transcripts.Count;
        if (transcripts.Count == 0 || pendingPairs.Count > 0)
        {
            FinishBenchmark(output, result, "transcripts_failed");
            yield break;
        }

        OpenArchives();
        BeginBenchmarkReply("archive_question", 0);
        PrepareQuestion(evidence.a, evidence.b);
        SendMessage();
        yield return new WaitWhile(() => replyPending);
        result.archiveQuestionSucceeded = lastReplyMilliseconds.HasValue;
        if (!result.archiveQuestionSucceeded)
        {
            result.replyFailures.Add(benchmarkReplyFailure);
            FinishBenchmark(output, result, "archive_question_failed");
            yield break;
        }

        VillagerData[] npcs = characters.Where(character => character != player).ToArray();
        for (int i = 0; i < BenchmarkReplies; i++)
        {
            SelectCharacter(npcs[i % npcs.Length]);
            view.Draft = BenchmarkQuestions[(i / npcs.Length) % BenchmarkQuestions.Length];
            BeginBenchmarkReply("reply", i + 1);
            SendMessage();
            yield return new WaitWhile(() => replyPending);
            if (lastReplyMilliseconds.HasValue)
                result.replyMilliseconds.Add(Math.Round(lastReplyMilliseconds.Value, 1));
            else
            {
                result.failedReplyCount++;
                result.replyFailures.Add(benchmarkReplyFailure);
            }
        }

        FinishBenchmark(output, result, result.failedReplyCount == 0 ? "ok" : "replies_failed");
    }

    private void BeginBenchmarkReply(string stage, int turn)
    {
        lastReplyMilliseconds = null;
        benchmarkReplyFailure = new BenchmarkReplyFailure { stage = stage, turn = turn, code = "not_started" };
    }

    private void RecordBenchmarkReplyFailure(AiResult<string> failure)
    {
        if (benchmarkReplyFailure == null)
            return;

        benchmarkReplyFailure.httpStatus = failure?.StatusCode ?? 0;
        benchmarkReplyFailure.code = failure?.ErrorCode ?? "missing_result";
    }

    private static void FinishBenchmark(string output, BenchmarkResult result, string status)
    {
        result.status = status;
        if (result.replyMilliseconds.Count > 0)
        {
            double[] ordered = result.replyMilliseconds.OrderBy(milliseconds => milliseconds).ToArray();
            result.p50Ms = ordered[(int)Math.Ceiling(0.50 * ordered.Length) - 1];
            result.p95Ms = ordered[(int)Math.Ceiling(0.95 * ordered.Length) - 1];
            result.maxMs = ordered[ordered.Length - 1];
        }

        try
        {
            string path = Path.GetFullPath(output);
            Directory.CreateDirectory(Path.GetDirectoryName(path));
            File.WriteAllText(path, JsonUtility.ToJson(result, true));
        }
        catch (Exception exception)
        {
            Debug.LogError($"[Fellowship] Impossible d’écrire le relevé ({exception.GetType().Name}).");
            Application.Quit(2);
            return;
        }

        Application.Quit(status == "ok" ? 0 : 1);
    }

    [Serializable]
    private sealed class BenchmarkResult
    {
        public string status;
        public int profileCount;
        public int fallbackProfileCount;
        public int pairCount;
        public int transcriptCount;
        public bool archiveQuestionSucceeded;
        public int failedReplyCount;
        public List<BenchmarkReplyFailure> replyFailures = new();
        public List<double> replyMilliseconds = new();
        public double p50Ms;
        public double p95Ms;
        public double maxMs;
    }

    [Serializable]
    private sealed class BenchmarkReplyFailure
    {
        public string stage;
        public int turn;
        public long httpStatus;
        public string code;
    }
}
