using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using UnityEngine;

public static class GameSaveManager
{
    private const string SAVE_FILE_NAME = "SaveData.json";
    public static string SavePath => Path.Combine(Application.persistentDataPath, SAVE_FILE_NAME);

    private static readonly object WriteGate = new object();
    private static Task writer;
    private static string pendingJson, pendingPath;
    private static Exception lastWriteError;

    // Snapshot on the Unity thread. Only plain strings and file I/O go to the worker.
    public static bool QueueSave(GameSaveData data)
    {
        if (data == null) return false;
        try
        {
            ReportWriteError();
            Normalize(data);
            data.hasSaveData = true;
            string json = JsonUtility.ToJson(data, false);
            string path = SavePath;
            lock (WriteGate)
            {
                // Coalesce superseded snapshots; the latest state is never overwritten by an older write.
                pendingJson = json;
                pendingPath = path;
                if (writer == null)
                    writer = Task.Run(DrainWrites);
            }
            return true;
        }
        catch (Exception e)
        {
            Debug.LogError("[SAVE] Lỗi chuẩn bị dữ liệu: " + e);
            return false;
        }
    }

    // Retain the original synchronous API for callers that need completion.
    public static bool Save(GameSaveData data) => QueueSave(data) && FlushPending();

    private static void DrainWrites()
    {
        while (true)
        {
            string json, path;
            lock (WriteGate)
            {
                if (pendingJson == null) { writer = null; return; }
                json = pendingJson;
                path = pendingPath;
                pendingJson = pendingPath = null;
            }
            try
            {
                string temp = path + ".tmp";
                File.WriteAllText(temp, json, new UTF8Encoding(false));
                // Replace atomically on the Windows build; do not delete the last good save first.
                if (File.Exists(path)) File.Replace(temp, path, null);
                else File.Move(temp, path);
                lock (WriteGate) lastWriteError = null;
            }
            catch (Exception e)
            {
                lock (WriteGate) lastWriteError = e;
            }
        }
    }

    private static bool ReportWriteError()
    {
        Exception error;
        lock (WriteGate) { error = lastWriteError; lastWriteError = null; }
        if (error == null) return true;
        Debug.LogError("[SAVE] Lỗi ghi file: " + error);
        return false;
    }

    // Called on the main thread before reads, deletes, application pause/quit.
    public static bool FlushPending()
    {
        Task active;
        lock (WriteGate) active = writer;
        if (active != null) active.GetAwaiter().GetResult();
        return ReportWriteError();
    }

    // Domain reload disabled: finish old writes before entering another Play Mode session.
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void ResetWriter()
    {
        FlushPending();
    }

    public static GameSaveData Load()
    {
        FlushPending();
        if (!File.Exists(SavePath)) return null;
        try
        {
            GameSaveData data = JsonUtility.FromJson<GameSaveData>(File.ReadAllText(SavePath, Encoding.UTF8));
            if (data == null || !data.hasSaveData) return null;
            if (data.saveVersion != 3 && data.saveVersion != 4 &&
                data.saveVersion != 5 && data.saveVersion != 6 && data.saveVersion != 7 && data.saveVersion != 8 && data.saveVersion != 9 && data.saveVersion != 10 && data.saveVersion != 11)
            {
                Debug.LogWarning("[SAVE] Save không tương thích với cấu trúc hiện tại. Hãy bắt đầu New Game.");
                return null;
            }

            if (data.chapterId == 1 && data.saveVersion < 9)
            { Debug.LogWarning("[SAVE] Save Chapter 1 trước bản test mới: cần New Game."); return null; }

            // Save C2 trước khi đồng bộ có thể đã ghi nhận mục tiêu cuối tử vong.
            // Không khôi phục lượt điều tra cuối cũ thành lượt kết luận bắt buộc mới.
            if (data.chapterId == 2 && data.saveVersion < 10 && data.finalChancePending)
            {
                Debug.LogWarning("[SAVE] Lượt cuối Chương 2 thuộc luật chơi cũ. Hãy bắt đầu New Game.");
                return null;
            }

            // Các Save Version 3-6 được nâng cấu trúc lên Version 7 khi đọc.
            // Những trường mới (imageResourcePath) là tùy chọn nên Save cũ vẫn đọc được.
            if (data.saveVersion >= 3 && data.saveVersion <= 6)
                data.saveVersion = 7;

            Normalize(data);
            return data;
        }
        catch (Exception e)
        {
            Debug.LogError("[SAVE] Lỗi đọc file: " + e);
            return null;
        }
    }

    public static bool HasSave()
    {
        GameSaveData data = Load();
        return data != null && data.hasSaveData;
    }

    public static void DeleteSave()
    {
        // No background write may recreate a deleted save after a win/loss/new game.
        FlushPending();
        try
        {
            if (File.Exists(SavePath)) File.Delete(SavePath);
            if (File.Exists(SavePath + ".tmp")) File.Delete(SavePath + ".tmp");
        }
        catch (Exception e) { Debug.LogError("[SAVE] Không xóa được Save: " + e); }
    }

    public static void LogSavePath() => Debug.Log("[SAVE] Đường dẫn: " + SavePath);

    private static void Normalize(GameSaveData d)
    {
        if (d.cases == null) d.cases = new System.Collections.Generic.List<CaseSaveData>();
        if (d.collectedEvidence == null) d.collectedEvidence = new System.Collections.Generic.List<CollectedEvidenceSaveData>();
        if (d.statements == null) d.statements = new System.Collections.Generic.List<StatementSaveData>();
        if (d.storyStatementOverrides == null) d.storyStatementOverrides = new System.Collections.Generic.List<StatementSaveData>();
        if (d.askedQuestionKeys == null) d.askedQuestionKeys = new System.Collections.Generic.List<string>();
        if (d.completedStoryKeys == null) d.completedStoryKeys = new System.Collections.Generic.List<string>();
        if (d.collectedCipherIds == null) d.collectedCipherIds = new System.Collections.Generic.List<string>();
        if (d.solvedCipherIds == null) d.solvedCipherIds = new System.Collections.Generic.List<string>();
        if (d.cipherOutcomes == null) d.cipherOutcomes = new System.Collections.Generic.List<CipherOutcomeSaveData>();
        if (d.deadCharacters == null) d.deadCharacters = new System.Collections.Generic.List<CharacterDeathSaveData>();
        if (d.completedTimelineCases == null) d.completedTimelineCases = new System.Collections.Generic.List<int>();
        if (d.timelineStatementChanges == null) d.timelineStatementChanges = new System.Collections.Generic.List<TimelineStatementChangeSaveData>();
        if (d.viewingCaseNumber < 1 || d.viewingCaseNumber > d.currentCaseNumber)
            d.viewingCaseNumber = d.currentCaseNumber;
        foreach (CaseSaveData c in d.cases)
            if (c != null && c.spawnedEvidence == null) c.spawnedEvidence = new System.Collections.Generic.List<SpawnedEvidenceSaveData>();
    }
}
