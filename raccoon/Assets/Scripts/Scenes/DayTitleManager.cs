using UnityEngine;
using UnityEngine.SceneManagement;

public sealed class DayTitleManager : MonoBehaviour
{
    [SerializeField] private GameObject[] dayPages;

    private void Awake()
    {
        int activePage = RaccoonGameState.DayToShow - 1;
        for (int i = 0; i < dayPages.Length; i++)
            dayPages[i].SetActive(i == activePage);
    }

    public void PlayDay()
    {
        switch (RaccoonGameState.DayToShow)
        {
            case 2:
                SceneManager.LoadScene("Alarm day2");
                break;
            case 3:
                SceneManager.LoadScene("Alarm day3");
                break;
            default:
                SceneManager.LoadScene("Alarm");
                break;
        }
    }
}
