using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class MemoryPathGame : MonoBehaviour
{
    [Header("Lives UI")]
    public LivesUI livesUI;

    [Header("Grid")]
    [Tooltip("Contenedor con GridLayoutGroup y 7x13 Buttons como hijos (ordenados por fila).")]
    public Transform gridParent;
    public int columns = 7;
    public int rows = 13;

    [Header("Sprites")]
    [Tooltip("Sprite por defecto (oculto).")]
    public Sprite defaultSprite;
    [Tooltip("Sprite para mostrar el camino (revelación).")]
    public Sprite pathSprite;
    [Tooltip("Sprite al pisar correctamente.")]
    public Sprite correctSprite;
    [Tooltip("Sprite al equivocarse.")]
    public Sprite errorSprite;

    [Header("Tiempos")]
    [Tooltip("Segundos que el camino se muestra al inicio.")]
    public float revealDuration = 10f;

    [Header("Intentos")]
    [Tooltip("Número de oportunidades totales.")]
    public int opportunities = 3;
    [Tooltip("Segundos que se re-muestra el camino tras un error.")]
    public float reRevealDuration = 3f;
    public Text attemptsText; // opcional

    [Header("UI Opcional")]
    public GameObject winPanel;
    public GameObject losePanel;
    public Text statusText; // opcional

    private List<Button> buttons = new List<Button>();
    private List<int> pathIndices = new List<int>();
    private int expectedStep = 0;
    private bool inputEnabled = false;
    private bool gameEnded = false;
    private int attemptsRemaining;

    [Header("Animación de Espera")]
    [Tooltip("Delay entre filas durante la animación de espera (barrido).")]
    public float attractRowDelay = 0.06f;

    // Estado interno (privados)
    private bool waitingForStart = false;
    private Coroutine attractRoutine;

    [Header("Audio")]
    [Tooltip("AudioSource para reproducir SFX (Play On Awake: OFF, Loop: OFF).")]
    public AudioSource sfxSource;

    [Tooltip("Sonido al iniciar la partida (tras tocar la pantalla).")]
    public AudioClip sfxStart;

    [Tooltip("Sonido al ganar.")]
    public AudioClip sfxWin;

    [Tooltip("Sonido al perder (sin oportunidades).")]
    public AudioClip sfxLose;

    [Tooltip("Opcional: sonido al equivocarse (cuando aún quedan oportunidades).")]
    public AudioClip sfxMistake;

    [Tooltip("Sonido al acertar un paso del camino.")]
    public AudioClip correctSfx;

    [Tooltip("Sonido al equivocarse en un paso (también puedes usar sfxMistake).")]
    public AudioClip errorSfx;

    // Mapa: índice de botón > orden dentro del camino
    private Dictionary<int, int> pathOrder = new Dictionary<int, int>();




    void Update()
    {
        // Cualquier toque/click inicia el juego si estamos esperando
        if (waitingForStart && (Input.GetMouseButtonDown(0) || Input.touchCount > 0))
        {
            BeginGame();
        }
    }

    private void PlaySfx(AudioClip clip, float volume = 1f)
    {
        if (clip != null && sfxSource != null)
        sfxSource.PlayOneShot(clip, volume);
    }


    void Awake()
    {
        if (gridParent == null)
        {
            Debug.LogError("[MemoryPathGame] Asigna 'gridParent' en el Inspector.");
            return;
        }

        buttons.Clear();
        for (int i = 0; i < gridParent.childCount; i++)
        {
            var btn = gridParent.GetChild(i).GetComponent<Button>();
            if (btn == null)
            {
                Debug.LogError($"[MemoryPathGame] El hijo {i} no tiene Button.");
                return;
            }
            buttons.Add(btn);
            btn.transition = Selectable.Transition.None;
        }

        int expected = columns * rows;
        if (buttons.Count != expected)
            Debug.LogWarning($"[MemoryPathGame] Se esperaban {expected} botones, pero hay {buttons.Count}.");

        for (int i = 0; i < buttons.Count; i++)
        {
            int capturedIndex = i;
            buttons[i].onClick.RemoveAllListeners();
            buttons[i].onClick.AddListener(() => OnTileClicked(capturedIndex));
        }
    }

    void Start()
    {
        if (losePanel) losePanel.SetActive(false);
        if (winPanel) winPanel.SetActive(false);

        attemptsRemaining = Mathf.Max(1, opportunities);
        UpdateAttemptsUI();

        if (livesUI) livesUI.Setup(opportunities, attemptsRemaining);


        // Ahora no inicia de inmediato: entra en modo espera con animación
        EnterWaitingMode();
    }

    private IEnumerator GameFlowRoutine()
    {
        bool ok = GeneratePathSimpleNoBranches();
        if (!ok)
        {
            Debug.LogWarning("[MemoryPathGame] No se pudo generar un camino válido tras varios intentos. Reintentando…");
            ok = GeneratePathSimpleNoBranches();
        }

        SetAllInteractable(false);
        PaintAll(defaultSprite);
        PaintPath(pathSprite);                 // mostrar camino
        yield return new WaitForSeconds(revealDuration);

        PaintAll(defaultSprite);               // ocultar
        expectedStep = 0;
        inputEnabled = true;
        gameEnded = false;
        SetAllInteractable(true);
        UpdateStatus("Recorre el camino en orden.");
    }

    // ========= GENERADOR SIN RAMIFICACIONES (DFS) =========
    private bool GeneratePathSimpleNoBranches()
    {
        pathIndices.Clear();
        bool[,] visited = new bool[rows, columns];

        int attempts = 0;
        while (attempts++ < 100)
        {
            for (int r = 0; r < rows; r++)
                for (int c = 0; c < columns; c++)
                    visited[r, c] = false;
            pathIndices.Clear();

            int startCol = Random.Range(0, columns);
            int startRow = 0;

            Stack<(int r, int c)> stack = new Stack<(int r, int c)>();
            stack.Push((startRow, startCol));
            visited[startRow, startCol] = true;
            pathIndices.Add(Idx(startRow, startCol));

            int safety = 0;
            while (stack.Count > 0 && safety++ < 5000)
            {
                var (cr, cc) = stack.Peek();
                if (cr == rows - 1) break;

                List<(int nr, int nc)> candidates = new List<(int, int)>();
                candidates.Add((cr + 1, cc)); // abajo
                candidates.Add((cr, cc - 1)); // izq
                candidates.Add((cr, cc + 1)); // der

                // shuffle
                for (int i = 0; i < candidates.Count; i++)
                {
                    int j = Random.Range(i, candidates.Count);
                    var tmp = candidates[i];
                    candidates[i] = candidates[j];
                    candidates[j] = tmp;
                }

                (int nr, int nc)? chosen = null;
                foreach (var cand in candidates)
                {
                    int nr = cand.nr, nc = cand.nc;
                    if (!Inside(nr, nc)) continue;
                    if (visited[nr, nc]) continue;
                    if (CountVisitedNeighbors(nr, nc, visited) == 1) // evita ramas/cruces
                    {
                        chosen = (nr, nc);
                        break;
                    }
                }

                if (chosen.HasValue)
                {
                    var (nr, nc) = chosen.Value;
                    visited[nr, nc] = true;
                    stack.Push((nr, nc));
                    pathIndices.Add(Idx(nr, nc));
                }
                else
                {
                    stack.Pop();
                    if (pathIndices.Count > 0) pathIndices.RemoveAt(pathIndices.Count - 1);
                }
            }

            if (pathIndices.Count > 0)
            {
                int lastIdx = pathIndices[pathIndices.Count - 1];
                if (Row(lastIdx) == rows - 1)
                {
                    // Construir mapa de orden para consultas O(1)
                    pathOrder.Clear();
                    for (int i = 0; i < pathIndices.Count; i++)
                        pathOrder[pathIndices[i]] = i;

                    return true;
                }
            }

        }

        return false;
    }

    private int CountVisitedNeighbors(int r, int c, bool[,] visited)
    {
        int count = 0;
        if (Inside(r - 1, c) && visited[r - 1, c]) count++; // arriba
        if (Inside(r + 1, c) && visited[r + 1, c]) count++; // abajo
        if (Inside(r, c - 1) && visited[r, c - 1]) count++; // izq
        if (Inside(r, c + 1) && visited[r, c + 1]) count++; // der
        return count;
    }

    private bool Inside(int r, int c) => r >= 0 && r < rows && c >= 0 && c < columns;
    private int Idx(int r, int c) => r * columns + c;
    private int Row(int idx) => idx / columns;

    // ========= Juego =========
    private void OnTileClicked(int clickedIndex)
    {
        if (!inputEnabled || gameEnded) return;

        // ¿Está esta casilla en el camino?
        if (!pathOrder.TryGetValue(clickedIndex, out int pos))
        {
            // No pertenece al camino -> error
            SetTileSprite(clickedIndex, errorSprite);
            HandleMistake();
            return;
        }

        // Si ya fue completada antes, simplemente ignorar (no penalizar)
        if (pos < expectedStep)
        {
            return; // clic en paso ya acertado: no hacer nada
        }

        // ¿Es el siguiente paso correcto?
        if (pos == expectedStep)
        {
            SetTileSprite(clickedIndex, correctSprite);
            PlaySfx(correctSfx);

            // Opcional: bloquear para evitar re-clics accidentales
            var btn = buttons[clickedIndex];
            if (btn) btn.interactable = false;

            expectedStep++;
            if (expectedStep >= pathIndices.Count)
                Win();
            return;
        }

        // pos > expectedStep -> intentó saltarse pasos -> error
        SetTileSprite(clickedIndex, errorSprite);
        HandleMistake();
    }


    private void HandleMistake()
    {
        PlaySfx(errorSfx);

        if (attemptsRemaining <= 1)
        {
            LoseFinal();
            return;
        }

        attemptsRemaining--;
        UpdateAttemptsUI();
        if (livesUI) livesUI.SetLives(attemptsRemaining);

        StartCoroutine(RevealAndResetAfterMistake());
    }

    private IEnumerator RevealAndResetAfterMistake()
    {
        inputEnabled = false;
        SetAllInteractable(false);
        UpdateStatus(attemptsRemaining == 1 ? "¡Última oportunidad!" : $"Te quedan {attemptsRemaining} oportunidades.");

        // deja visible el sprite de error un instante
        yield return new WaitForSeconds(0.35f);

        // Re-mostrar camino
        PaintAll(defaultSprite);
        PaintPath(pathSprite);
        yield return new WaitForSeconds(Mathf.Max(0.1f, reRevealDuration));

        // Ocultar y reiniciar progreso
        PaintAll(defaultSprite);
        expectedStep = 0;
        inputEnabled = true;
        SetAllInteractable(true);
        UpdateStatus("Intenta de nuevo.");
    }

    private void Win()
    {
        gameEnded = true;
        inputEnabled = false;
        SetAllInteractable(false);
        UpdateStatus("¡Ganaste!");
        if (winPanel) winPanel.SetActive(true);
        PlaySfx(sfxWin);
    }

    private void LoseFinal()
    {
        if (livesUI) livesUI.SetLives(0);
        gameEnded = true;
        inputEnabled = false;
        SetAllInteractable(false);
        UpdateStatus("Sin oportunidades. Observa el camino correcto.");
        if (losePanel) losePanel.SetActive(true);
        StartCoroutine(ShowPathAfterLose());
        PlaySfx(sfxLose);

    }

    private IEnumerator ShowPathAfterLose()
    {
        yield return new WaitForSeconds(0.6f);
        PaintAll(defaultSprite);
        PaintPath(pathSprite);
    }

    // ========= Utilidades visuales (sprites) =========
    private void PaintPath(Sprite s)
    {
        foreach (var idx in pathIndices)
            SetTileSprite(idx, s);
    }

    private void PaintAll(Sprite s)
    {
        for (int i = 0; i < buttons.Count; i++)
            SetTileSprite(i, s);
    }

    private void SetTileSprite(int index, Sprite s)
    {
        if (index < 0 || index >= buttons.Count) return;
        var img = buttons[index].GetComponent<Image>();
        if (img != null)
        {
            img.sprite = s;
            img.color = Color.white; // asegura que no quede tintado
            img.preserveAspect = true;
        }
    }

    private void SetAllInteractable(bool value)
    {
        for (int i = 0; i < buttons.Count; i++)
            buttons[i].interactable = value;
    }

    private void UpdateStatus(string msg)
    {
        if (statusText != null)
            statusText.text = msg;
    }

    private void UpdateAttemptsUI()
    {
        if (attemptsText != null)
            attemptsText.text = $"Intentos: {attemptsRemaining}/{Mathf.Max(1, opportunities)}";
    }

    public void RestartGame()
    {
        StopAllCoroutines();
        if (losePanel) losePanel.SetActive(false);
        if (winPanel) winPanel.SetActive(false);

        attemptsRemaining = Mathf.Max(1, opportunities);
        UpdateAttemptsUI();

        // En vez de empezar al tiro, volvemos al modo espera animado
        EnterWaitingMode();
        if (livesUI) livesUI.Setup(opportunities, attemptsRemaining);
    }

    // ---- MODO ESPERA Y ANIMACIÓN ----
    private void EnterWaitingMode()
    {
        waitingForStart = true;
        inputEnabled = false;
        gameEnded = false;

        SetAllInteractable(false);
        PaintAll(defaultSprite);
        UpdateStatus("Toca para comenzar");

        if (attractRoutine != null) StopCoroutine(attractRoutine);
        attractRoutine = StartCoroutine(AttractLoop());
    }

    private IEnumerator AttractLoop()
    {
        while (waitingForStart)
        {
            // Barrido verde (arriba -> abajo)
            for (int r = 0; r < rows && waitingForStart; r++)
            {
                PaintRow(r, pathSprite);
                yield return new WaitForSeconds(attractRowDelay);
            }

            // Barrido blanco (abajo -> arriba)
            for (int r = rows - 1; r >= 0 && waitingForStart; r--)
            {
                PaintRow(r, defaultSprite);
                yield return new WaitForSeconds(attractRowDelay);
            }
        }
    }

    private void BeginGame()
    {
        PlaySfx(sfxStart);

        waitingForStart = false;

        if (attractRoutine != null)
        {
            StopCoroutine(attractRoutine);
            attractRoutine = null;
        }

        PaintAll(defaultSprite);
        UpdateStatus("Observa el camino…");

        StartCoroutine(GameFlowRoutine());
    }

    // Pinta una fila completa con un sprite (usado por la animación)
    private void PaintRow(int row, Sprite s)
    {
        int start = row * columns;
        int end = Mathf.Min(start + columns, buttons.Count);
        for (int i = start; i < end; i++)
            SetTileSprite(i, s);
    }

}
