using LiteFramework.Services.UI.Layer;


namespace LiteFramework.Services.UI.Form
{
    /// <summary>按页面 ID 读取登记的定义。</summary>
    public interface IPageCatalog
    {
        PageDefinition Get(int id);
    }
}
