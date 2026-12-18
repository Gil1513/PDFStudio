using System.ComponentModel;

namespace PDFStudio.Mobile.Services.Biblioteca;

/// <summary>Uma linha das listas de documentos (Início e Arquivos).</summary>
public sealed class ItemDocumento : INotifyPropertyChanged
{
    private ImageSource? _miniatura;
    private bool _favorito;

    public required string Caminho { get; init; }
    public required string Nome { get; init; }
    public string Detalhe { get; init; } = "";
    public DateTime Data { get; init; }
    public long Tamanho { get; init; }

    public bool Favorito
    {
        get => _favorito;
        set { if (_favorito != value) { _favorito = value; Avisar(nameof(Favorito)); } }
    }

    public ImageSource? Miniatura
    {
        get => _miniatura;
        set { _miniatura = value; Avisar(nameof(Miniatura)); }
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private void Avisar(string nome) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nome));
}
