using UnityEngine;

public class AudioToggle : MonoBehaviour
{
    [Header("Iconos")]
    public GameObject iconSoundOn;   // Se muestra cuando hay sonido
    public GameObject iconSoundOff;  // Se muestra cuando está en mute

    [SerializeField] private bool muted = false;

    void Start()
    {
        // Sincroniza con el estado actual del AudioListener
        muted = AudioListener.volume <= 0f;
        Apply();
    }

    // Asigna este método al onClick del botón
    public void Toggle()
    {
        muted = !muted;
        Apply();
    }

    private void Apply()
    {
        AudioListener.volume = muted ? 0f : 1f;

        if (iconSoundOn)  iconSoundOn.SetActive(!muted);
        if (iconSoundOff) iconSoundOff.SetActive(muted);
    }
}
