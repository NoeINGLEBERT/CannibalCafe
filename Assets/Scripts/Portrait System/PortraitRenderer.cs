using UnityEngine;
using UnityEngine.UI;

public enum PortraitRenderMode { Full, Partial, Default }

public class PortraitRenderer : MonoBehaviour
{
    public PortraitDatabase database;

    public Image background;
    private GameObject currentBody;

    [SerializeField] GameObject defaultBody;
    [SerializeField] Sprite defaultBackground;
    [SerializeField] Color defaultBackgroundColor;

    public void Render(PortraitData data, PortraitRenderMode mode)
    {
        if (mode == PortraitRenderMode.Default)
        {
            RenderDefault();
            return;
        }

        if (mode == PortraitRenderMode.Partial)
        {
            RenderPartial(data);
        }
        else
        {
            RenderFull(data);
        }
    }

    public void RenderFull(PortraitData data)
    {
        background.sprite = database.backgrounds[data.backgroundIndex];
        background.color = Color.Lerp(
            new Color(64f / 255f, 2f / 255f, 69f / 255f),
            new Color(1f, 0f, 32f / 255f), 
            data.backgroundRedness
        );

        SpawnBody(data);

        PortraitBody body = currentBody.GetComponent<PortraitBody>();

        body.hair.sprite = data.isMale ? database.hairMale[data.hairIndex] : database.hairFemale[data.hairIndex];

        if (data.hasEyes)
        {
            body.eyes.sprite = database.eyes[data.eyesIndex];
            body.eyes.color = EvaluateRedness(data.eyesRedness);
        }
        else body.eyes.gameObject.SetActive(false);

        if (data.hasMouth)
        {
            body.mouth.sprite = database.mouths[data.mouthIndex];
            body.mouth.color = EvaluateRedness(data.mouthRedness);
        }
        else body.mouth.gameObject.SetActive(false);

        if (data.hasBlood)
        {
            body.blood.sprite = database.bloodStains[data.bloodIndex];
        }
        else body.blood.gameObject.SetActive(false);
    }

    void RenderPartial(PortraitData data)
    {
        background.sprite = defaultBackground;
        background.color = Color.red;

        SpawnBody(data);

        PortraitBody body = currentBody.GetComponent<PortraitBody>();

        body.eyes.gameObject.SetActive(false);
        body.mouth.gameObject.SetActive(false);
        body.blood.gameObject.SetActive(false);
    }

    void RenderDefault()
    {
        background.sprite = defaultBackground;
        background.color = defaultBackgroundColor;

        if (currentBody != null)
            Destroy(currentBody);

        currentBody = Instantiate(defaultBody, transform);

        PortraitBody body = currentBody.GetComponent<PortraitBody>();

        body.eyes.gameObject.SetActive(false);
        body.mouth.gameObject.SetActive(false);
        body.blood.gameObject.SetActive(false);
    }

    void SpawnBody(PortraitData data)
    {
        if (currentBody != null)
            Destroy(currentBody);

        currentBody = Instantiate(
            database.bodyPrefabs[data.bodyIndex],
            transform
        );
    }

    Color EvaluateRedness(float redness)
    {
        redness = Mathf.Clamp01(redness);

        if (redness <= 0.5f)
            return Color.Lerp(
                Color.white,
                new Color(242f / 255f, 242f / 255f, 230f / 255f),
                redness * 2f
            );

        return Color.Lerp(
            new Color(242f / 255f, 242f / 255f, 230f / 255f),
            new Color(1f, 0f, 32f / 255f),
            (redness - 0.5f) * 2f
        );
    }
}