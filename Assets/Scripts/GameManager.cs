using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using UnityEngine;

public class GameManager : MonoBehaviour
{
    // Singleton instance for easy global access
    public static GameManager Instance { get; private set; }

    public enum GameStatus
    {
        Playing,
        Won,
        Lost
    }

    // One entry per wave, editable in the Inspector
    [System.Serializable]
    public class WaveSettings
    {
        public int enemiesToDefeat = 3;
        public float spawnInterval = 3f;       // seconds between spawns
        public int maxAlive = 2;               // enemies allowed in the arena at once
        public float speedMultiplier = 1f;     // enemy move/lunge speed
        public float strengthMultiplier = 1f;  // how hard enemies knock the player back
        public Color tint = Color.clear;       // enemy color this wave; alpha 0 keeps the prefab's color
    }

    [Header("Game Settings")]
    [SerializeField] private int startingLives = 3;

    [Header("Waves")]
    [SerializeField]
    private List<WaveSettings> waves = new List<WaveSettings>
    {
        new WaveSettings { enemiesToDefeat = 3, spawnInterval = 3f,   maxAlive = 2, speedMultiplier = 1f,    strengthMultiplier = 1f,   tint = Color.clear },
        new WaveSettings { enemiesToDefeat = 4, spawnInterval = 2.2f, maxAlive = 3, speedMultiplier = 1.15f, strengthMultiplier = 1.2f, tint = new Color(1f, 0.6f, 0.2f) },
        new WaveSettings { enemiesToDefeat = 5, spawnInterval = 1.5f, maxAlive = 4, speedMultiplier = 1.3f,  strengthMultiplier = 1.4f, tint = new Color(1f, 0.25f, 0.25f) },
    };
    [SerializeField] private float timeBetweenWaves = 2.5f; // pause + banner before each wave starts

    [Header("Game State")]
    [SerializeField] private GameStatus currentStatus = GameStatus.Playing;
    private int currentLives;
    private int enemiesDefeated = 0;
    private int currentWaveIndex = 0;
    private bool betweenWaves;

    // Kill target now comes from the current wave instead of a fixed number
    private int targetEnemies => waves[currentWaveIndex].enemiesToDefeat;

    [Header("References")]
    [SerializeField] private HUDController hud;
    [SerializeField] private SpawnSystem spawnSystem;

    public GameStatus CurrentStatus => currentStatus;

    private void Awake()
    {
        // Enforce Singleton pattern
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
    }

    private void Start()
    {
        //make sure time runs if the scene was reloaded after a game end
        Time.timeScale = 1f;

        currentLives = startingLives;
        currentStatus = GameStatus.Playing;

        // Find HUD if not assigned in the Inspector
        if (hud == null)
        {
            hud = FindFirstObjectByType<HUDController>();
            if (hud == null)
            {
                UnityEngine.Debug.LogWarning("GameManager: No HUDController found in the scene.");
            }
        }

        // Find spawner if not assigned in the Inspector
        if (spawnSystem == null)
        {
            spawnSystem = FindFirstObjectByType<SpawnSystem>();
            if (spawnSystem == null)
            {
                UnityEngine.Debug.LogWarning("GameManager: No SpawnSystem found in the scene.");
            }
        }

        // Initialize HUD display
        UpdateHUD();

        StartCoroutine(StartWave(0));
    }

    // Clears the arena, shows the wave banner, waits, then tells the spawner to start the wave
    private IEnumerator StartWave(int index)
    {
        betweenWaves = true;
        if (spawnSystem != null)
            spawnSystem.EndWave();

        currentWaveIndex = index;
        enemiesDefeated = 0;
        UpdateHUD();

        bool finalWave = index == waves.Count - 1;
        if (hud != null)
            hud.ShowWaveBanner(finalWave ? "FINAL WAVE" : "WAVE " + (index + 1));

        UnityEngine.Debug.Log("Starting wave " + (index + 1) + " / " + waves.Count);

        yield return new WaitForSeconds(timeBetweenWaves);

        if (currentStatus != GameStatus.Playing) yield break; // lost during the break

        betweenWaves = false;
        if (spawnSystem != null)
            spawnSystem.BeginWave(waves[index]);
    }

    public void EnemyDefeated()
    {
        // Do nothing if the game is already over
        if (currentStatus != GameStatus.Playing) return;
        if (betweenWaves) return; // stray kills during the break don't count toward the next wave

        enemiesDefeated++;
        UpdateHUD();

        UnityEngine.Debug.Log("Enemies Defeated: " + enemiesDefeated + " / " + targetEnemies);

        if (enemiesDefeated >= targetEnemies)
        {
            // Clearing the last wave wins; otherwise move on to the next one
            if (currentWaveIndex >= waves.Count - 1)
                WinGame();
            else
                StartCoroutine(StartWave(currentWaveIndex + 1));
        }
    }

    public void LoseLife()
    {
        // Do nothing if the game is already over
        if (currentStatus != GameStatus.Playing) return;

        currentLives--;
        UpdateHUD();

        UnityEngine.Debug.Log("Lives remaining: " + currentLives);

        if (currentLives <= 0)
        {
            LoseGame();
        }
    }

    private void UpdateHUD()
    {
        if (hud != null)
        {
            hud.UpdateLives(currentLives);
            hud.UpdateEnemies(enemiesDefeated, targetEnemies);
        }
    }

    private void WinGame()
    {
        currentStatus = GameStatus.Won;
        UnityEngine.Debug.Log("YOU WIN!");

        //ui first then freeze
        if (hud != null)
            hud.ShowEndMessage("YOU WIN");

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopMusic();
            AudioManager.Instance.PlaySound(AudioManager.Instance.winSound);
        }

        Time.timeScale = 0f;
    }

    private void LoseGame()
    {
        currentStatus = GameStatus.Lost;
        UnityEngine.Debug.Log("GAME OVER");

        //ui first then freeze
        if (hud != null)
            hud.ShowEndMessage("YOU LOSE");

        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.StopMusic();
            AudioManager.Instance.PlaySound(AudioManager.Instance.loseSound);
        }

        Time.timeScale = 0f;
    }
}
