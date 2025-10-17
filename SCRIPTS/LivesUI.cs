using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class LivesUI : MonoBehaviour
{
    [Tooltip("Imagenes (UI Image) que representan las vidas de IZQ a DER.")]
    public List<Image> icons = new List<Image>();

    [Header("Sprites (OBLIGATORIOS)")]
    public Sprite onSprite;   // luz encendida (verde)
    public Sprite offSprite;  // luz apagada (gris)

    private int currentLives = 0;
    private int maxLives = 0;

    /// <summary>Configura el total y el valor actual. Llama al iniciar o al reiniciar.</summary>
    public void Setup(int maxLives, int currentLives)
    {
        this.maxLives = Mathf.Max(0, maxLives);
        SetLives(currentLives, true);
    }

    /// <summary>Establece las vidas actuales y refresca la UI.</summary>
    public void SetLives(int lives, bool immediate = false)
    {
        int cap = (maxLives > 0) ? maxLives : icons.Count;
        currentLives = Mathf.Clamp(lives, 0, cap);
        Redraw();
    }

    /// <summary>Resta 1 vida y refresca.</summary>
    public void LoseOne()
    {
        SetLives(currentLives - 1);
    }

    private void Redraw()
    {
        int n = icons.Count;
        if (n == 0) return;

        for (int i = 0; i < n; i++)
        {
            var img = icons[i];
            if (!img) continue;

            bool lit = i < currentLives;
            var s = lit ? onSprite : offSprite;

            // Forzar el cambio de sprite
            img.overrideSprite = s;
            img.sprite = s;
            img.color = Color.white;     // sin tintes
            img.preserveAspect = true;
        }
    }
}
