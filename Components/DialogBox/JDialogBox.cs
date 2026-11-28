using UnityEngine;
using TMPro;
using System.Collections.Generic;
using System.Collections;
using System;
using UnityEngine.InputSystem;
using System.Text.RegularExpressions;

public class JDialogBox : MonoBehaviour
{
    public enum SpeakerDisplayMode
    {
        NONE,
        INLINE,
        SEPARATE
    }

    private const string DEFAULT_INLINE_SPEAKER_FORMAT = "<b>{0}:</b> {1}";

    [SerializeField] private TextMeshProUGUI dialogTextField;
    [SerializeField] private InputActionReference nextDialogInput;
    [SerializeField] private float typingSpeed = 0.03f;

    [Header("Speaker Settings")]
    [SerializeField] private string speakerTranslationExtraColumn = "SPEAKER"; // Require to add an extra column in the translation file to specify the speaker for each dialog line
    [SerializeField] private SpeakerDisplayMode speakerDisplayMode = SpeakerDisplayMode.INLINE;
    [Tooltip("Optional")][SerializeField] private TextMeshProUGUI speakerTextField;
    [Tooltip("Optional")][SerializeField] private GameObject speakerTextContainer;

    private List<string> dialogTexts = new List<string>();
    private List<string> dialogSpeakers = new List<string>();
    private int currentDialogIndex = 0;
    private bool isTyping = false;
    private Coroutine typingCoroutine = null;
    private Action onDialogComplete;

    private void OnEnable()
    {
        if (nextDialogInput != null)
        {
            nextDialogInput.action.Enable();
            nextDialogInput.action.performed += OnNextDialogPerformed;
        }
    }

    private void OnDisable()
    {
        if (nextDialogInput != null)
        {
            nextDialogInput.action.performed -= OnNextDialogPerformed;
            nextDialogInput.action.Disable();
        }
    }

    private void OnNextDialogPerformed(InputAction.CallbackContext context)
    {
        NextDialog();
    }

    /// <summary>
    /// Shows the dialog box and starts displaying the dialog texts for the given dialogTextId.
    /// </summary>
    /// <param name="dialogTextId"></param>
    /// <param name="onComplete"></param>
    public void ShowDialog(string dialogTextId, Action onComplete = null)
    {
        gameObject.SetActive(true);
        onDialogComplete = onComplete;

        FetchDialogTexts(dialogTextId);

        if (dialogTexts.Count == 0)
        {
            Debug.LogWarning($"No dialog texts found for ID: {dialogTextId}");
            CloseDialog();
            return;
        }

        currentDialogIndex = 0;
        StartTyping(dialogTexts[currentDialogIndex]);
    }

    /// <summary>
    /// Fetches dialog texts from JTranslations based on the provided dialogTextId and populates the dialogTexts list.
    /// </summary>
    /// <param name="dialogTextId"></param>
    private void FetchDialogTexts(string dialogTextId)
    {
        // Get all texts from JTranslations starting with DIALOG_ and ending with _x (x as the order number)
        dialogTexts.Clear();
        dialogSpeakers.Clear();

        int maxIndex = 20;
        int index = 1;
        while (true)
        {
            string key = $"DIALOG_{dialogTextId}_{index}";

            if (!JTranslations.DoesKeyExist(key))
                break;

            string speaker = JTranslations.TryGetColumn(key, speakerTranslationExtraColumn, out string speakerKey)
                ? JTranslations.Get(speakerKey)
                : null;

            dialogTexts.Add(JTranslations.Get(key));
            dialogSpeakers.Add(speaker);
            index++;

            if (index > maxIndex)
            {
                Debug.LogWarning($"Maximum dialog index reached for {dialogTextId}.");
                break;
            }
        }
    }

    /// <summary>
    /// Starts the typing effect for the given dialog text in the dialogTextField. If a typing effect is already in progress, it stops it before starting a new one.
    /// </summary>
    /// <param name="dialogText"></param>
    private void StartTyping(string dialogText)
    {
        int instantCharacters = 0;
        if (dialogSpeakers[currentDialogIndex] != null)
        {
            if (speakerDisplayMode == SpeakerDisplayMode.SEPARATE && speakerTextField != null)
            {
                speakerTextContainer?.SetActive(true);
                speakerTextField.text = dialogSpeakers[currentDialogIndex];
            }
            else if (speakerDisplayMode == SpeakerDisplayMode.INLINE)
            {
                instantCharacters = dialogSpeakers[currentDialogIndex].Length + Regex.Replace(DEFAULT_INLINE_SPEAKER_FORMAT, "<.*?>", "").Replace("{0}", "").Replace("{1}", "").Length;
                dialogText = string.Format(DEFAULT_INLINE_SPEAKER_FORMAT, dialogSpeakers[currentDialogIndex], dialogText);
            }
            else
            {
                speakerTextContainer?.SetActive(false);
            }
        }
        else
        {
            speakerTextContainer?.SetActive(false);
        }

        if (typingSpeed <= 0f)
        {
            dialogTextField.text = dialogText;
            Debug.LogWarning("Typing speed is set to 0 or less. Displaying full text without typing effect.");
            return;
        }

        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
        }

        typingCoroutine = StartCoroutine(TypeText(dialogText, instantCharacters));
    }

    /// <summary>
    /// Types the dialog text character by character in the dialogTextField.
    /// </summary>
    /// <param name="dialogText"></param>
    /// <param name="instantCharacters"></param>
    private IEnumerator TypeText(string dialogText, int instantCharacters = 0)
    {
        isTyping = true;

        dialogTextField.text = dialogText;
        dialogTextField.maxVisibleCharacters = instantCharacters;
        dialogTextField.ForceMeshUpdate();
        int total = dialogTextField.textInfo.characterCount;

        float elapsed = 0f;
        while (dialogTextField.maxVisibleCharacters < total)
        {
            elapsed += Time.unscaledDeltaTime;
            dialogTextField.maxVisibleCharacters = Mathf.Min(total, instantCharacters + (int)(elapsed / typingSpeed));
            yield return null;
        }

        isTyping = false;
    }

    /// <summary>
    /// Moves to the next dialog text or closes the dialog box if all texts have been displayed
    /// </summary>
    public void NextDialog()
    {
        if (isTyping)
        {
            SkipTyping();
            return;
        }

        currentDialogIndex++;

        if (currentDialogIndex < dialogTexts.Count)
        {
            StartTyping(dialogTexts[currentDialogIndex]);
        }
        else
        {
            CloseDialog();
        }
    }

    /// <summary>
    /// Skips the typing effect and immediately displays the full dialog text in the dialogTextField.
    /// </summary>
    private void SkipTyping()
    {
        if (typingCoroutine != null)
        {
            StopCoroutine(typingCoroutine);
        }

        dialogTextField.maxVisibleCharacters = int.MaxValue;
        isTyping = false;
    }

    /// <summary>
    /// Closes the dialog box and stops any ongoing typing effect.
    /// </summary>
    public void CloseDialog()
    {
        if (gameObject.activeSelf)
        {
            if (typingCoroutine != null)
            {
                StopCoroutine(typingCoroutine);
            }

            gameObject.SetActive(false);
            onDialogComplete?.Invoke();
        }
    }
}