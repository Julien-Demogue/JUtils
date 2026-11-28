using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;

/// <summary>
/// Manages the retrieval, storage, and access to multilingual translations for your Unity application.
/// <para>Setup:</para>
/// <list type="bullet">
/// <item><description>Create a JTranslationConfig ScriptableObject asset and place it in a Resources folder.</description></item>
/// <item><description>Create a Google Sheet with columns: KEY, EN, FR, etc.</description></item>
/// <item><description>Add languages by extending the Language enum and updating PopulateDictionary().</description></item>
/// <item><description>Publish the Google Sheet to the web as "tab-separated values".</description></item>
/// <item><description>Update the config asset with your published sheet URL.</description></item>
/// </list>
/// <para>Features:</para>
/// <list type="bullet">
/// <item><description>Parameters: Use {0}, {1}, etc. in translations (e.g., "You have {0} new messages").</description></item>
/// <item><description>Sections: Lines starting with # in the CSV are ignored (useful for organizing translations).</description></item>
/// </list>
/// </summary>
public class JTranslations
{
    // Enum for supported languages
    // Add more languages as needed
    public enum Language
    {
        EN,
        FR,
    }

    private static JTranslationConfig translationConfig;

    private const string CSV_SEPARATOR = "\t"; // Tab-separated values
    private const string VAR_IDENTIFIER = "{x}";
    private const string SECTION_IDENTIFIER = "#";

    private static Language currentLanguage = Language.FR; // Default language
    public static event Action OnLanguageChanged;

    private static Dictionary<string, Dictionary<Language, string>> translations = new();
    private static Dictionary<string, string[]> translationVariables = new();
    private static Dictionary<string, Dictionary<string, string>> extraColumns = new();

    /// <summary>
    /// Gets the translation configuration from the Resources folder.
    /// </summary>
    private static JTranslationConfig TranslationConfig
    {
        get
        {
            if (translationConfig == null)
            {
                translationConfig = Resources.Load<JTranslationConfig>("JTranslationConfig");
                if (translationConfig == null)
                {
                    Debug.LogError("JTranslationConfig asset not found in Resources folder.");
                }
            }
            return translationConfig;
        }
    }

    /// <summary>
    /// Fetches translations from the Google Sheets URL and saves them to a CSV file.
    /// </summary>
    /// <returns>Returns true if the fetch was successful, otherwise false.</returns>
    public static async Task<bool> FetchTranslations()
    {
        if (TranslationConfig == null)
        {
            Debug.LogError("Translation configuration is not set.");
            return false;
        }

        // Send a web request to fetch the CSV file from Google Sheets
        using var www = UnityEngine.Networking.UnityWebRequest.Get(TranslationConfig.GoogleSheetUrl);
        var operation = www.SendWebRequest();

        while (!operation.isDone)
        {
            await Task.Yield();
        }

        if (www.result != UnityEngine.Networking.UnityWebRequest.Result.Success)
        {
            Debug.LogError("Failed to fetch translations: " + www.error);
            return false;
        }

        string csvText = www.downloadHandler.text;

        // Save the csv file to the specified path
        string filePath = GetTranslationFilePath();
        if (string.IsNullOrEmpty(filePath)) return false;

        Directory.CreateDirectory(TranslationConfig.LangFolderPath);
        File.WriteAllText(filePath, csvText);
        Debug.Log($"Translations saved to {filePath}");

        PopulateDictionary();

        return true;
    }

    // Populate the dictionary with translations from the CSV file
    private static void PopulateDictionary()
    {
        if (TranslationConfig == null)
        {
            Debug.LogError("Translation configuration is not set.");
            return;
        }

        translations.Clear();
        extraColumns.Clear();

        string filePath = GetTranslationFilePath();
        if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath))
        {
            Debug.LogError($"Translation file not found at {filePath}");
            return;
        }

        // Read the CSV file
        string[] lines = File.ReadAllLines(filePath);
        if (lines.Length <= 1 || string.IsNullOrWhiteSpace(lines[0]))
        {
            Debug.LogError("Translation file is empty or has no valid data.");
            return;
        }

        string[] headers = lines[0].Split(CSV_SEPARATOR);
        if (headers.Length <= 1)
        {
            Debug.LogError("Translation file must have at least one key and one language column.");
            return;
        }

        // Identify each column from its header
        Dictionary<int, Language> languageColumns = new();
        Dictionary<int, string> extraColumnNames = new();
        for (int column = 1; column < headers.Length; column++)
        {
            string header = headers[column].Trim();
            if (string.IsNullOrEmpty(header))
            {
                continue;
            }

            if (Enum.TryParse(header, true, out Language language))
            {
                languageColumns[column] = language;
            }
            else
            {
                extraColumnNames[column] = header;
            }
        }

        // Backward compatibility: no header matches the enum -> old behavior, languages in enum order after the key
        if (languageColumns.Count == 0)
        {
            Debug.LogWarning("No column header matches the Language enum. Using column order instead (EN, FR...). Rename the headers to match the enum.");
            Language[] languages = (Language[])Enum.GetValues(typeof(Language));
            for (int column = 1; column < headers.Length && column - 1 < languages.Length; column++)
            {
                languageColumns[column] = languages[column - 1];
                extraColumnNames.Remove(column);
            }
        }

        // Parse the csv content and populate the dictionaries
        for (int i = 1; i < lines.Length; i++)
        {
            // Don't trim the whole line: it would remove the tabs of empty trailing cells
            string line = lines[i];
            if (string.IsNullOrWhiteSpace(line))
            {
                continue;
            }

            string[] values = line.Split(CSV_SEPARATOR);
            string key = values[0].Trim();

            if (string.IsNullOrEmpty(key) || key.StartsWith(SECTION_IDENTIFIER))
            {
                continue;
            }

            if (values.Length != headers.Length)
            {
                Debug.LogWarning($"Line {i + 1} in translation file has a different number of columns than the header: {line}");
                continue;
            }

            // An empty cell is a missing translation: Get() returns the key with a warning
            Dictionary<Language, string> languageValues = new();
            foreach (KeyValuePair<int, Language> languageColumn in languageColumns)
            {
                string value = values[languageColumn.Key].Trim();
                if (!string.IsNullOrEmpty(value))
                {
                    languageValues[languageColumn.Value] = value;
                }
            }

            // A line without any translation is ignored, as before
            if (languageValues.Count == 0)
            {
                continue;
            }

            translations[key] = languageValues;

            foreach (KeyValuePair<int, string> extraColumn in extraColumnNames)
            {
                string value = values[extraColumn.Key].Trim();
                if (string.IsNullOrEmpty(value))
                {
                    continue;
                }

                if (!extraColumns.TryGetValue(key, out Dictionary<string, string> keyColumns))
                {
                    keyColumns = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                    extraColumns[key] = keyColumns;
                }

                keyColumns[extraColumn.Value] = value;
            }
        }
    }

    /// <summary>
    /// Gets the translation for a given key in the current language.
    /// </summary>
    /// <param name="key">The key for the translation.</param>
    /// <param name="varValues">Optional variable values to replace in the translation string.</param>
    /// <returns>The translated string if found, otherwise returns the key.</returns>
    public static string Get(string key, params string[] varValues)
    {
        if (TranslationConfig == null)
        {
            Debug.LogError("Translation configuration is not set.");
            return key;
        }

        if (string.IsNullOrEmpty(key))
        {
            Debug.LogWarning("Key is null or empty.");
            return string.Empty;
        }

        // Ensure translations are loaded before attempting to get a translation
        if (!AreTranslationsLoaded())
        {
            PopulateDictionary();

            if (!AreTranslationsLoaded())
            {
                Debug.LogError("Translations dictionary is still empty after initialization.");
                return key;
            }
        }

        if (translations.TryGetValue(key, out var langDict))
        {
            if (langDict.TryGetValue(currentLanguage, out var translation))
            {
                if (varValues != null && varValues.Length > 0)
                {
                    // Store variable values for future reference
                    translationVariables.TryAdd(key, varValues);
                }
                else
                {
                    // Try to get previously stored variable values
                    if (translationVariables.TryGetValue(key, out string[] value))
                    {
                        varValues = value;
                    }
                }

                if (varValues != null)
                {
                    // Replace variable identifiers with provided values
                    for (int i = 0; i < varValues.Length; i++)
                    {
                        string varIdentifier = VAR_IDENTIFIER.Replace("x", i.ToString());
                        translation = translation.Replace(varIdentifier, varValues[i], StringComparison.Ordinal);
                    }
                }

                return translation;
            }
            else
            {
                Debug.LogWarning($"Translation for key '{key}' not found in language '{currentLanguage}'.");
                return key;
            }
        }
        else
        {
            Debug.LogWarning($"Key '{key}' not found in translations.");
            return key;
        }
    }

    /// <summary>
    /// Tries to get the value of a specific column for a given key.
    /// </summary>
    /// <param name="key"></param>
    /// <param name="columnName"></param>
    /// <param name="value"></param>
    /// <returns></returns>
    public static bool TryGetColumn(string key, string columnName, out string value)
    {
        value = null;

        if (string.IsNullOrEmpty(key) || string.IsNullOrEmpty(columnName))
        {
            return false;
        }

        if (!AreTranslationsLoaded())
        {
            PopulateDictionary();
        }

        return extraColumns.TryGetValue(key, out Dictionary<string, string> keyColumns)
            && keyColumns.TryGetValue(columnName, out value);
    }

    /// <summary>
    /// Checks if translations have been loaded.
    /// </summary>
    /// <returns>Returns true if translations are loaded, otherwise false.</returns>
    public static bool AreTranslationsLoaded()
    {
        return translations.Count > 0;
    }

    /// <summary>
    /// Sets the current language for translations.
    /// </summary>
    /// <param name="language">The language to set as current.</param>
    public static void SetLanguage(Language language)
    {
        currentLanguage = language;
        OnLanguageChanged?.Invoke();
    }

    /// <summary>
    /// Gets the file path for the translation CSV file.
    /// </summary>
    /// <returns>The file path as a string.</returns>
    public static string GetTranslationFilePath()
    {
        if (TranslationConfig == null)
        {
            Debug.LogError("Translation configuration is not set.");
            return string.Empty;
        }

        return $"{TranslationConfig.LangFolderPath}/{TranslationConfig.LangFileName}";
    }

    /// <summary>
    /// Checks if a key exists in the translations.
    /// </summary>
    /// <param name="key">The key to check.</param>
    /// <returns>Returns true if the key exists, otherwise false.</returns>
    public static bool DoesKeyExist(string key)
    {
        if (!AreTranslationsLoaded())
        {
            PopulateDictionary();
        }

        return translations.ContainsKey(key);
    }
}