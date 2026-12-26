namespace DeepCleaner.Core.Models;

/// <summary>
/// مستوى سلامة عنصر التنظيف.
/// </summary>
public enum SafetyLevel
{
    /// <summary>كاش أو ملف مؤقت يُعاد بناؤه — مسحه افتراضيًا آمن.</summary>
    Safe,

    /// <summary>قد يؤثر على ميزة أو يتطلب إعادة تنزيل — يتطلب تأكيد المستخدم.</summary>
    Caution,

    /// <summary>لا يُمس أبدًا (ملفات نظام/مستخدم حرجة).</summary>
    Forbidden
}
