using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace DrawingStudio.App.Converters
{
    public class StringToColorConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is string colorString && !string.IsNullOrEmpty(colorString))
            {
                try
                {
                    // 如果是以 # 开头的十六进制颜色值
                    if (colorString.StartsWith("#"))
                    {
                        return (Color)ColorConverter.ConvertFromString(colorString);
                    }
                    
                    // 尝试直接转换预定义颜色名称
                    return (Color)ColorConverter.ConvertFromString(colorString);
                }
                catch
                {
                    // 如果转换失败，返回默认颜色（黑色）
                    return Colors.Black;
                }
            }

            // 默认返回黑色
            return Colors.Black;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (value is Color color)
            {
                return color.ToString();
            }
            
            return Colors.Black.ToString();
        }
    }
}