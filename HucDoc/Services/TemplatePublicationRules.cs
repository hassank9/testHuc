namespace HucDoc;

// A document may have only manually bound fields or only repeating course fields.
// No minimum field count, special demo names, or mandatory field names are imposed.
public static class TemplatePublicationRules
{
    public static string? Problem(bool hasObsoleteMarkers,IEnumerable<string> allLocations,IEnumerable<string> nonCourseLocations,IEnumerable<string> mappingTokens,bool typeActive)
    {
        if(!typeActive)return "نوع الوثيقة معطل. فعّل النوع أو اختر نوعاً نشطاً في معلومات القالب.";
        if(hasObsoleteMarkers)return "يحتوي القالب نصوصاً رمزية قديمة. اربط المواضع مباشرة أولاً.";
        if(!allLocations.Any())return "لا توجد حقول مرتبطة في ملف القالب. افتح الربط وحدد نصاً متغيراً واحداً على الأقل.";
        var locations=nonCourseLocations.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var mappings=mappingTokens.ToList();
        if(mappings.Distinct(StringComparer.OrdinalIgnoreCase).Count()!=mappings.Count)return "توجد تعريفات حقول مكررة في القالب.";
        var defined=mappings.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var missing=locations.Except(defined,StringComparer.OrdinalIgnoreCase).ToArray();
        if(missing.Length>0)return "بعض مواضع في القالب بلا تعريفات. افتح الربط واحفظ الحقول: "+string.Join("، ",missing);
        var unused=defined.Except(locations,StringComparer.OrdinalIgnoreCase).ToArray();
        if(unused.Length>0)return "توجد تعريفات حقول بلا مواضع. اربطها داخل الملف أو احذفها من قائمة الحقول: "+string.Join("، ",unused);
        return null;
    }
}
