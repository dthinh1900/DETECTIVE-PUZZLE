using System;
using System.Collections.Generic;

[Serializable]
public class EndingDialogueData
{
    public int chapterId;
    public List<EndingCaseExplanationData> caseExplanations = new List<EndingCaseExplanationData>();
    public List<MainStoryDialogueData> deductionFinalDialogues = new List<MainStoryDialogueData>();
    public List<MainStoryDialogueData> cipherTrapDialogues = new List<MainStoryDialogueData>();
    public List<MainStoryDialogueData> loseDialogues = new List<MainStoryDialogueData>();
    public List<EndingBranchLoseData> branchLoseDialogues = new List<EndingBranchLoseData>();
    public List<EndingBranchWinData> branchWinDialogues = new List<EndingBranchWinData>();
    public List<MainStoryDialogueData> winClosingDialogues = new List<MainStoryDialogueData>();
}

[Serializable]
public class EndingCaseExplanationData
{
    public string targetId;
    public List<MainStoryDialogueData> dialogues = new List<MainStoryDialogueData>();
}

[Serializable]
public class EndingBranchLoseData
{
    public string branchId;
    public List<MainStoryDialogueData> dialogues = new List<MainStoryDialogueData>();
}

[Serializable]
public class EndingBranchWinData
{
    public string branchId;
    public List<MainStoryDialogueData> dialogues = new List<MainStoryDialogueData>();
}
