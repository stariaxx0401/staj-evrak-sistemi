using StajEvrakSistemi.Models;

namespace StajEvrakSistemi.Services;

// ===== form alanları (Belgeden doldur için) =====
public class OcrSonuc
{
    public EvrakYukleViewModel Form { get; set; } = new();
    public bool IsverenImzaVar { get; set; }
    public bool IsverenKaseVar { get; set; }
    public bool OgrenciOnayImzali { get; set; }
    public bool DanismanOnayDolu { get; set; }
}

// ===== imza, kaşe ve onay alanları (doküman 6.4) =====
public class OnayDurumu
{
    public bool IsverenImzaVar { get; set; }
    public bool IsverenKaseVar { get; set; }
    public bool OgrenciOnayImzali { get; set; }
    public bool DanismanOnayDolu { get; set; }

    // modelin her alanda ne gördüğü, deneme sırasında raporda gösteriliyor
    public string IsverenGorunen { get; set; } = "";
    public string OgrenciGorunen { get; set; } = "";
    public string DanismanGorunen { get; set; } = "";
}