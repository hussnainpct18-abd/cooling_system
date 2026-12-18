import { Bell, Clock3, Droplets, Layers, Thermometer } from 'lucide-react';
import { AccentButton } from '../../components/ui/GlassButton';
import { Menu } from '../../components/ui/Menu';
import { LAYER_LABELS, type Layer } from './cityData';

/** Chooses what the markers show: weather, data freshness, or the open alerts of each city's rooms. */
export function LayerMenu({
  value,
  onChange,
  placement = 'bottom',
}: {
  value: Layer;
  onChange: (layer: Layer) => void;
  placement?: 'top' | 'bottom';
}) {
  return (
    <Menu
      label="Map layer"
      placement={placement}
      items={[
        {
          key: 'temperature',
          label: LAYER_LABELS.temperature,
          icon: <Thermometer size={16} />,
          checked: value === 'temperature',
          onSelect: () => onChange('temperature'),
        },
        {
          key: 'humidity',
          label: LAYER_LABELS.humidity,
          icon: <Droplets size={16} />,
          checked: value === 'humidity',
          onSelect: () => onChange('humidity'),
        },
        {
          key: 'freshness',
          label: LAYER_LABELS.freshness,
          icon: <Clock3 size={16} />,
          checked: value === 'freshness',
          onSelect: () => onChange('freshness'),
        },
        {
          key: 'alerts',
          label: LAYER_LABELS.alerts,
          icon: <Bell size={16} />,
          checked: value === 'alerts',
          onSelect: () => onChange('alerts'),
        },
      ]}
      trigger={(props) => (
        <AccentButton {...props} icon={<Layers size={18} aria-hidden="true" />}>
          Layers: {LAYER_LABELS[value]}
        </AccentButton>
      )}
    />
  );
}
