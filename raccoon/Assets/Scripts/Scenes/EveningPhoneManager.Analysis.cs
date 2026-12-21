using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public sealed partial class EveningPhoneManager
{
    private GameObject analysis;
    private Text analysisText;
    private ScrollRect analysisScroll;
    private readonly List<string> roundAnalysis = new();

    private static readonly (string Header, string Prompt, string Priority, string Reason)[] AnalysisMessages =
    {
        ("组长-老陈 19:14", "那个源文件你存哪了？", "同事类（组长-老陈·上级私聊）", "规则1：同事优先；上级私聊优先于平级群聊，应最先回。"),
        ("工作群(8) 19:06", "@你 周报模板发一下", "同事类（工作群(8)·平级群聊）", "规则1、2：先回上级私聊；工作群询问周报模板，应回复工作相关内容。"),
        ("妈妈 19:28", "最近过得怎么样啊", "家人类（妈妈）", "规则1：问候状况可以回笑脸或正常回复；同事回完才轮到家人。"),
        ("工作群(8) 19:22", "大家明天中午吃什么", "同事类（工作群(8)·午餐消息）", "规则2：午餐是工作群里的非工作话题，选择不回复。"),
        ("爸爸 19:33", "钱够不够花", "家人类（爸爸）", "规则1：同事优先于家人；这条关心近况的消息可以正常回复。"),
        ("朋友-阿哲 19:39", "周末一起打球吗", "朋友类（阿哲）", "规则1：朋友排在同事和家人之后；打球邀约可以正常回复。"),
        ("朋友-小满 19:45", "之前提过的那家音像店上新了", "朋友类（小满·音像店）", "规则3：朋友问音乐商店的事情，选择不回复。"),
        ("朋友-小满 19:52", "上次你没回，这次总该回我了吧——还是那家店", "朋友类（小满·音像店追问）", "规则3：这条追问仍是音乐商店话题，选择不回复。"),
    };

    private void SetupAnalysis()
    {
        analysis = evening.Find("analysis").gameObject;
        analysisText = analysis.transform.Find("analysis text").GetComponent<Text>();
        DisableCopiedButton(analysisText);
        Bind(analysis.transform.Find("play_button"), OpenNextPage).interactable = true;
        Bind(results.transform.Find("analysis_button"), ShowAnalysis).interactable = true;

        var viewport = new GameObject("Analysis scroll area", typeof(RectTransform), typeof(Image),
            typeof(RectMask2D), typeof(ScrollRect));
        var rect = (RectTransform)viewport.transform;
        rect.SetParent(analysis.transform, false);
        rect.anchorMin = new Vector2(0.06f, 0.20f);
        rect.anchorMax = new Vector2(0.94f, 0.72f);
        rect.offsetMin = new Vector2(0f, -30f);
        rect.offsetMax = new Vector2(0f, -50f);
        viewport.GetComponent<Image>().color = Color.clear;

        RectTransform textRect = analysisText.rectTransform;
        textRect.SetParent(rect, false);
        textRect.localScale = Vector3.one;
        textRect.anchorMin = new Vector2(0f, 1f);
        textRect.anchorMax = new Vector2(1f, 1f);
        textRect.pivot = new Vector2(0.5f, 1f);
        textRect.anchoredPosition = Vector2.zero;
        textRect.sizeDelta = Vector2.zero;
        analysisText.alignment = TextAnchor.UpperLeft;
        analysisText.fontSize = 30;
        analysisText.color = new Color32(244, 238, 219, 255);
        analysisText.horizontalOverflow = HorizontalWrapMode.Wrap;
        analysisText.verticalOverflow = VerticalWrapMode.Overflow;
        analysisText.supportRichText = false;

        analysisScroll = viewport.GetComponent<ScrollRect>();
        analysisScroll.viewport = rect;
        analysisScroll.content = textRect;
        analysisScroll.horizontal = false;
        analysisScroll.movementType = ScrollRect.MovementType.Clamped;
        analysisScroll.scrollSensitivity = 45f;
        analysis.SetActive(false);
    }

    private void RecordAnalysis(ReplyTarget target, int option, bool correctContent, ReplyTarget priority)
    {
        var details = AnalysisMessages[(int)target.Kind];
        bool correctOrder = target == priority;
        string mark = correctOrder && correctContent ? "√" : "×";
        string actual = option == 0 ? "不回复" : $"「{target.Options[option - 1]}」";
        string contentNote = correctContent ? "" : "（内容不符）";

        var acceptable = new List<string>();
        for (int i = 1; i <= target.Options.Length; i++)
        {
            if (IsCorrectReply(target.Kind, i))
                acceptable.Add($"「{target.Options[i - 1]}」");
        }
        string expected = IsCorrectReply(target.Kind, 0)
            ? "不回复"
            : "回复" + string.Join("或", acceptable);
        string orderNote = correctOrder ? "" :
            "1.顺序不符：当时应先处理" + AnalysisMessages[(int)priority.Kind].Priority + "。2.";
        roundAnalysis.Add(
            $"{mark} 【第{handledCount + 1}回合】{details.Header}：{details.Prompt}\n" +
            $"你的回复：{actual}{contentNote}。 | 正解：{orderNote}{expected}。\n" +
            $"依据：{details.Reason}");
    }

    private void ShowAnalysis()
    {
        analysisText.text = "共" + errorCount + "条消息回复错误。" + "\n\n" +
            string.Join("\n\n", roundAnalysis);
        analysis.transform.SetAsLastSibling();
        analysis.SetActive(true);
        results.gameObject.SetActive(false);

        Canvas.ForceUpdateCanvases();
        analysisText.rectTransform.SetSizeWithCurrentAnchors(RectTransform.Axis.Vertical,
            Mathf.Max(analysisScroll.viewport.rect.height, analysisText.preferredHeight));
        Canvas.ForceUpdateCanvases();
        analysisScroll.verticalNormalizedPosition = 1f;
    }
}

