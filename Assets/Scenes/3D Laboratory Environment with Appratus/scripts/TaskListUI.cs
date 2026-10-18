using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class TaskListUI : MonoBehaviour
{
    public TMP_FontAsset font;            // optional custom font
    public string doneMark = "[X]";
    public string todoMark = "[  ]";

    List<TMP_Text> rows = new List<TMP_Text>();
    RectTransform fill;
    TMP_Text feedback;
    ScenarioManager sm;

    void Start()
    {
        sm = ScenarioManager.Instance;

        // dark background so the text is readable
        var bgImage = gameObject.AddComponent<Image>();
        bgImage.color = new Color(0, 0, 0, 0.55f);

        var layout = gameObject.AddComponent<VerticalLayoutGroup>();
        layout.padding = new RectOffset(15, 15, 15, 15);
        layout.spacing = 8;
        layout.childControlWidth = true;
        layout.childControlHeight = true;
        layout.childForceExpandWidth = true;
        layout.childForceExpandHeight = false;

        // progress bar
        var bg = new GameObject("BarBG", typeof(RectTransform), typeof(Image), typeof(LayoutElement));
        bg.transform.SetParent(transform, false);
        bg.GetComponent<Image>().color = new Color(1, 1, 1, 0.2f);
        bg.GetComponent<LayoutElement>().preferredHeight = 16;

        var f = new GameObject("BarFill", typeof(RectTransform), typeof(Image));
        f.transform.SetParent(bg.transform, false);
        f.GetComponent<Image>().color = new Color(0.2f, 0.9f, 0.3f);
        fill = f.GetComponent<RectTransform>();
        fill.anchorMin = Vector2.zero;
        fill.anchorMax = new Vector2(0, 1);
        fill.offsetMin = Vector2.zero;
        fill.offsetMax = Vector2.zero;

        // one row per task
        foreach (var step in sm.steps) rows.Add(CreateText(26));

        // feedback line
        feedback = CreateText(28);
        feedback.color = Color.yellow;

        sm.onStepCompleted.AddListener(Refresh);
        sm.onFeedback.AddListener(ShowFeedback);
        Refresh();
    }

    TMP_Text CreateText(int size)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(transform, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.fontSize = size;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }

    void Refresh()
    {
        int done = sm.CompletedSteps;
        for (int i = 0; i < rows.Count; i++)
        {
            bool finished = i < done;
            string desc = sm.steps[i].description;

            rows[i].text = finished
                ? doneMark + " <s>" + desc + "</s>"   // checked and crossed out
                : todoMark + " " + desc;

            rows[i].color = finished ? new Color(0.3f, 1f, 0.4f)
                          : i == done ? Color.white
                          : new Color(1f, 1f, 1f, 0.5f);
        }
        fill.anchorMax = new Vector2((float)done / sm.steps.Count, 1);
    }

    void ShowFeedback(string msg)
    {
        StopAllCoroutines();
        StartCoroutine(FeedbackRoutine(msg));
    }

    IEnumerator FeedbackRoutine(string msg)
    {
        feedback.text = msg;
        yield return new WaitForSeconds(2f);
        feedback.text = "";
    }
}