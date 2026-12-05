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
