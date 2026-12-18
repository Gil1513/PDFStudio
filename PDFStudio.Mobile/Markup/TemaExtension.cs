using Microsoft.Maui.Controls.Xaml;

namespace PDFStudio.Mobile.Markup;

/// <summary>
/// {t:Tema Texto} = cor "Texto" do tema atual: junta as chaves TextoClaro e TextoEscuro de Colors.xaml
/// num AppThemeBinding. As telas só citam a chave do SISTEMA.md, nunca um hex.
/// </summary>
[ContentProperty(nameof(Chave))]
public sealed class TemaExtension : IMarkupExtension<BindingBase>
{
    public string Chave { get; set; } = "";

    public BindingBase ProvideValue(IServiceProvider serviceProvider)
    {
        var recursos = Application.Current?.Resources
            ?? throw new InvalidOperationException("Recursos do aplicativo ainda não existem.");
        if (!recursos.TryGetValue(Chave + "Claro", out var claro) || !recursos.TryGetValue(Chave + "Escuro", out var escuro))
            throw new KeyNotFoundException($"Cor de tema '{Chave}' não existe em Colors.xaml.");
        var extensao = new AppThemeBindingExtension { Light = (Color)claro, Dark = (Color)escuro };
        return ((IMarkupExtension<BindingBase>)extensao).ProvideValue(serviceProvider);
    }

    object IMarkupExtension.ProvideValue(IServiceProvider serviceProvider) => ProvideValue(serviceProvider);
}
