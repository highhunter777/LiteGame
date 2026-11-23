using LiteGame.App.Contracts.Navigation;
using LiteFramework.Services.UI.Feedback;

namespace LiteGame.App.Pages
{
    /// <summary>反馈页面与默认中文文案；调用方文案和页面作者文案继续由原通路提供。</summary>
    public static class FeedbackConfiguration
    {
        public static FeedbackOptions Create()
            => new FeedbackOptions(
                PageIds.Tmp_Dialog_201, PageIds.Tmp_Dialog_206, PageIds.Tmp_Loading, PageIds.Tmp_Toast,
                loadingMessage: "加载中…", retryText: "重试", confirmText: "确认", exitText: "退出");
    }
}
