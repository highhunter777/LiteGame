using LiteGame.HotFramework.UI.Layer;


namespace LiteGame.HotFramework.UI.Form
{
    /// <summary>按页面 ID 读取登记的定义。</summary>
    public interface IPageCatalog
    {
        PageDefinition Get(int id);
    }
}
