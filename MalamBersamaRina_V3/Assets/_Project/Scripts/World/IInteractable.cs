namespace MRezStudio
{
    public interface IInteractable
    {
        /// <summary>Teks yang ditampilkan saat pemain mengarahkan kamera. null = tidak bisa berinteraksi saat ini.</summary>
        string GetPrompt(PlayerController player);
        void Interact(PlayerController player);
    }
}
