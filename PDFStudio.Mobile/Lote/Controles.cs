using PDFStudio.Mobile.Converter;
using PDFStudio.Mobile.Organizar;

namespace PDFStudio.Mobile.Lote;

/// <summary>Peças de tela das opções do Lote, no visual do app (as cores vêm só do tema).</summary>
internal static class Controles
{
    public static VerticalStackLayout Pilha(params View[] itens)
    {
        var pilha = new VerticalStackLayout { Spacing = 8 };
        foreach (var item in itens) pilha.Add(item);
        return pilha;
    }

    /// <summary>Um campo de texto com o rótulo em cima.</summary>
    public static (View Visual, Entry Entrada) Campo(string rotulo, string? valor, string? dica = null, Keyboard? teclado = null, bool senha = false)
    {
        var (caixa, entrada) = Campos.Entrada(valor, dica, teclado);
        entrada.IsPassword = senha;
        if (senha) entrada.Placeholder = rotulo; // Campo de senha: sem SemanticProperties.Description, que no Android junta o texto digitado à descrição e faria o leitor de tela falar a senha. A dica (Placeholder) já diz o que é o campo.
        else SemanticProperties.SetDescription(entrada, rotulo);
        var pilha = new VerticalStackLayout { Spacing = 4 };
        pilha.Add(Montagem.Rotulo(rotulo));
        pilha.Add(caixa);
        return (pilha, entrada);
    }

    /// <summary>Só a caixa, sem rótulo (para ficar dentro de uma opção de <see cref="GrupoEscolha"/>).</summary>
    public static (View Visual, Entry Entrada) CampoSimples(string? valor, string? dica, Keyboard? teclado = null)
    {
        var (caixa, entrada) = Campos.Entrada(valor, dica, teclado);
        caixa.HorizontalOptions = LayoutOptions.Fill;
        caixa.Margin = new Thickness(0, 4, 0, 0);
        return (caixa, entrada);
    }

    /// <summary>Onde o número vai na página: em cima ou embaixo, e à esquerda, no centro ou à direita (coluna 0, 1, 2).</summary>
    public static (View Visual, Func<(bool Alto, int Coluna)> Ler) Posicao(bool altoPadrao, int colunaPadrao)
    {
        var linha = new GrupoEscolha([("No pé da página", null), ("No alto da página", null)], altoPadrao ? 1 : 0);
        var coluna = new GrupoEscolha([("À esquerda", null), ("No centro", null), ("À direita", null)], colunaPadrao);
        return (Pilha(Montagem.Rotulo("Posição"), linha, coluna), () => (linha.Selecionado == 1, coluna.Selecionado));
    }
}
