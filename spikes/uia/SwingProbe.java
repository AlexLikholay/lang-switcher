// Throwaway window of spike 016 (ticket 016): Swing fields for the UIA measurements.
// Run with a JDK 11 or later: java spikes/uia/SwingProbe.java

import java.awt.GridLayout;
import javax.swing.BorderFactory;
import javax.swing.JFrame;
import javax.swing.JLabel;
import javax.swing.JPanel;
import javax.swing.JPasswordField;
import javax.swing.JScrollPane;
import javax.swing.JTextArea;
import javax.swing.JTextField;
import javax.swing.SwingUtilities;
import javax.swing.WindowConstants;

public class SwingProbe {
    public static void main(String[] args) {
        SwingUtilities.invokeLater(() -> {
            JFrame frame = new JFrame("Spike 016 - Swing fields");
            frame.setDefaultCloseOperation(WindowConstants.EXIT_ON_CLOSE);
            JPanel panel = new JPanel(new GridLayout(0, 1, 4, 4));
            panel.setBorder(BorderFactory.createEmptyBorder(12, 12, 12, 12));

            JTextField text = new JTextField(30);
            text.setName("probe-text");
            panel.add(new JLabel("JTextField"));
            panel.add(text);

            JPasswordField password = new JPasswordField(30);
            password.setName("probe-password");
            panel.add(new JLabel("JPasswordField"));
            panel.add(password);

            JTextArea area = new JTextArea(3, 30);
            area.setName("probe-area");
            panel.add(new JLabel("JTextArea"));
            panel.add(new JScrollPane(area));

            frame.add(panel);
            frame.pack();
            frame.setLocationRelativeTo(null);
            frame.setVisible(true);
        });
    }
}
