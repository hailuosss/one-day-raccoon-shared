using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public sealed class OfficeManager : RaccoonScene
{
    [SerializeField] private Text[] labels;
    [SerializeField] private GameObject memo;
    [SerializeField] private Text officeLine;
    [SerializeField] private Button officeNext;
    private int dialogueIndex;

    private void Start()
    {
        ApplyPixelFont(labels);
        if (RaccoonGameState.BoardedTrain == false)
            officeLine.text = "同事发来消息：你到哪了？";
        RaccoonGameState.BoardedTrain = null;
        StartConfiguredSounds();
    }

    public void AdvanceOffice()
    {
        if (dialogueIndex++ == 0)
        {
            memo.SetActive(true);
            officeLine.text = "同事：昨天那版挺好的。今天照着改回第一版就行。";
            return;
        }
        if (dialogueIndex == 2)
        {
            officeLine.text = "她把便签压在石头下，抬头看了一眼窗外的树。";
            return;
        }
        SceneManager.LoadScene("SlideLayout");
    }
}
